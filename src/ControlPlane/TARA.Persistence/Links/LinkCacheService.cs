using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace TARA.Persistence.Links;

public sealed class LinkCacheMetrics
{
    private long _hits;
    private long _misses;
    private long _invalidations;
    private long _errors;
    public long Hits => Interlocked.Read(ref _hits);
    public long Misses => Interlocked.Read(ref _misses);
    public long Invalidations => Interlocked.Read(ref _invalidations);
    public long Errors => Interlocked.Read(ref _errors);
    public void Hit() => Interlocked.Increment(ref _hits);
    public void Miss() => Interlocked.Increment(ref _misses);
    public void Invalidated() => Interlocked.Increment(ref _invalidations);
    public void Error() => Interlocked.Increment(ref _errors);
}

/// <summary>
/// Optional non-sensitive response cache (analytics/report data only). Disabled by default.
/// Memory provider is available for single-node/dev; Redis provider is optional and never fails the request.
/// Keys include environment, access scope and invalidation version to prevent cross-tenant collisions.
/// </summary>
public sealed class LinkCacheService : IAsyncDisposable
{
    private readonly IConfiguration _configuration;
    private readonly ILogger<LinkCacheService> _logger;
    private readonly LinkCacheMetrics _metrics;
    private readonly ConcurrentDictionary<string, MemoryEntry> _memory = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<Guid, long> _versions = new();
    private readonly SemaphoreSlim _connectGate = new(1, 1);
    private IConnectionMultiplexer? _multiplexer;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public LinkCacheService(IConfiguration configuration, ILogger<LinkCacheService> logger, LinkCacheMetrics metrics)
    {
        _configuration = configuration;
        _logger = logger;
        _metrics = metrics;
    }

    public LinkCacheMetrics Metrics => _metrics;
    public bool Enabled => _configuration.GetValue("Tara:Link:Cache:Enabled", false);
    private string Provider => (_configuration["Tara:Link:Cache:Provider"] ?? "Memory").Trim();

    public async Task<T> GetOrCreateAsync<T>(
        Guid environmentId,
        string scopeKey,
        string cacheKey,
        Func<CancellationToken, Task<T>> factory,
        TimeSpan? ttl = null,
        CancellationToken cancellationToken = default)
    {
        if (!Enabled)
            return await factory(cancellationToken);

        var version = await GetVersionAsync(environmentId, cancellationToken);
        var key = BuildKey(environmentId, scopeKey, cacheKey, version);
        var effectiveTtl = ttl ?? TimeSpan.FromSeconds(Math.Clamp(_configuration.GetValue("Tara:Link:Cache:TtlSeconds", 30), 1, 3600));

        if (string.Equals(Provider, "Redis", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(RedisConnectionString()))
        {
            try
            {
                var db = await GetDatabaseAsync(cancellationToken);
                var stored = await db.StringGetAsync(key);
                if (stored.HasValue)
                {
                    var value = JsonSerializer.Deserialize<T>(stored.ToString(), JsonOptions);
                    if (value is not null)
                    {
                        _metrics.Hit();
                        return value;
                    }
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _metrics.Error();
                _logger.LogWarning(ex, "Redis cache read failed; falling back to source.");
            }
        }
        else if (_memory.TryGetValue(key, out var entry) && entry.ExpiresUtc > DateTime.UtcNow)
        {
            try
            {
                var value = (T)entry.Value;
                _metrics.Hit();
                return value;
            }
            catch (InvalidCastException)
            {
                _memory.TryRemove(key, out _);
            }
        }

        _metrics.Miss();
        var result = await factory(cancellationToken);
        if (string.Equals(Provider, "Redis", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(RedisConnectionString()))
        {
            try
            {
                var db = await GetDatabaseAsync(cancellationToken);
                await db.StringSetAsync(key, JsonSerializer.Serialize(result, JsonOptions), effectiveTtl);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _metrics.Error();
                _logger.LogWarning(ex, "Redis cache write failed.");
            }
        }
        else
        {
            if (_memory.Count > 5000)
            {
                foreach (var pair in _memory.Where(p => p.Value.ExpiresUtc <= DateTime.UtcNow).Take(1000))
                    _memory.TryRemove(pair.Key, out _);
            }
            _memory[key] = new MemoryEntry(result!, DateTime.UtcNow.Add(effectiveTtl));
        }

        return result;
    }

    public async Task InvalidateEnvironmentAsync(Guid environmentId, CancellationToken cancellationToken = default)
    {
        var next = Interlocked.Increment(ref _versionCounter);
        _versions[environmentId] = next;
        _metrics.Invalidated();
        if (string.Equals(Provider, "Redis", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(RedisConnectionString()))
        {
            try
            {
                var db = await GetDatabaseAsync(cancellationToken);
                var remote = await db.StringIncrementAsync($"tara:lnk:cache:ver:{environmentId:N}");
                _versions[environmentId] = remote;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _metrics.Error();
                _logger.LogWarning(ex, "Redis cache invalidation failed.");
            }
        }
    }

    private async Task<long> GetVersionAsync(Guid environmentId, CancellationToken cancellationToken)
    {
        if (string.Equals(Provider, "Redis", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(RedisConnectionString()))
        {
            try
            {
                var db = await GetDatabaseAsync(cancellationToken);
                var raw = await db.StringGetAsync($"tara:lnk:cache:ver:{environmentId:N}");
                if (raw.HasValue && long.TryParse(raw.ToString(), out var remote))
                    return remote;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _metrics.Error();
                _logger.LogWarning(ex, "Redis cache version read failed; using local version.");
            }
        }

        return _versions.GetValueOrDefault(environmentId);
    }

    private static string BuildKey(Guid environmentId, string scopeKey, string cacheKey, long version)
    {
        var scopeHash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(scopeKey))).ToLowerInvariant()[..24];
        var keyHash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(cacheKey))).ToLowerInvariant();
        return $"tara:lnk:cache:{environmentId:N}:v{version}:{scopeHash}:{keyHash}";
    }

    private string? RedisConnectionString() => _configuration["Tara:Link:Cache:RedisConnectionString"];

    private async Task<IDatabase> GetDatabaseAsync(CancellationToken cancellationToken)
    {
        if (_multiplexer is { IsConnected: true })
            return _multiplexer.GetDatabase();
        await _connectGate.WaitAsync(cancellationToken);
        try
        {
            if (_multiplexer is { IsConnected: true })
                return _multiplexer.GetDatabase();
            var options = ConfigurationOptions.Parse(RedisConnectionString()!);
            options.AbortOnConnectFail = false;
            options.ConnectTimeout = 1000;
            options.SyncTimeout = 1000;
            _multiplexer = await ConnectionMultiplexer.ConnectAsync(options);
            return _multiplexer.GetDatabase();
        }
        finally
        {
            _connectGate.Release();
        }
    }

    private long _versionCounter;

    public async ValueTask DisposeAsync()
    {
        if (_multiplexer is not null)
        {
            await _multiplexer.CloseAsync();
            _multiplexer.Dispose();
        }
        _connectGate.Dispose();
    }

    private sealed record MemoryEntry(object Value, DateTime ExpiresUtc);
}
