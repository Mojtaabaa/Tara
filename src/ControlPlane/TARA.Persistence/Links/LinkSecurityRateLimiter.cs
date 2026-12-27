using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace TARA.Persistence.Links;

public sealed record LinkSecurityRateLimitDecision(bool Allowed, int RetryAfterSeconds, bool Unavailable = false);

public interface ILinkSecurityRateLimiter
{
    Task<LinkSecurityRateLimitDecision> TryAcquireAsync(
        string scope,
        string key,
        int limitPerMinute,
        CancellationToken cancellationToken);
}

/// <summary>
/// Multi-node fixed-window limiter for password verification and sensitive API controls.
/// Uses Redis when configured; Redis failure is fail-closed for security controls.
/// </summary>
public sealed class LinkSecurityRateLimiter : ILinkSecurityRateLimiter, IAsyncDisposable
{
    private readonly SemaphoreSlim _connectGate = new(1, 1);
    private readonly ConcurrentDictionary<string, WindowState> _local = new(StringComparer.Ordinal);
    private readonly IConfiguration _configuration;
    private readonly ILogger<LinkSecurityRateLimiter> _logger;
    private long _nextCleanupTicks;
    private IConnectionMultiplexer? _multiplexer;

    public LinkSecurityRateLimiter(IConfiguration configuration, ILogger<LinkSecurityRateLimiter> logger)
    {
        _configuration = configuration;
        _logger = logger;
    }

    private bool UseRedis =>
        _configuration.GetValue("Tara:Link:RateLimit:Distributed:Enabled", false) &&
        !string.IsNullOrWhiteSpace(_configuration["Tara:Link:RateLimit:Distributed:RedisConnectionString"]);

    public async Task<LinkSecurityRateLimitDecision> TryAcquireAsync(
        string scope,
        string key,
        int limitPerMinute,
        CancellationToken cancellationToken)
    {
        if (limitPerMinute <= 0)
            return new LinkSecurityRateLimitDecision(true, 0);

        var normalizedKey = HashKey(key);
        if (UseRedis)
        {
            try
            {
                var db = await GetDatabaseAsync(cancellationToken);
                var window = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 60;
                var redisKey = $"tara:lnk:sec:rl:{scope}:{normalizedKey}:{window}";
                var count = await db.StringIncrementAsync(redisKey);
                if (count == 1)
                    await db.KeyExpireAsync(redisKey, TimeSpan.FromSeconds(120));
                var retryAfter = (int)Math.Max(1, 60 - (DateTimeOffset.UtcNow.ToUnixTimeSeconds() % 60));
                return new LinkSecurityRateLimitDecision(count <= limitPerMinute, retryAfter);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.LogWarning(ex, "Redis security rate limiter unavailable; failing closed for scope {Scope}.", scope);
                return new LinkSecurityRateLimitDecision(false, 60, Unavailable: true);
            }
        }

        return LocalAcquire($"{scope}:{normalizedKey}", limitPerMinute);
    }

    private LinkSecurityRateLimitDecision LocalAcquire(string key, int limitPerMinute)
    {
        var now = DateTimeOffset.UtcNow;
        var windowStart = now.ToUnixTimeSeconds() / 60;
        var state = _local.GetOrAdd(key, _ => new WindowState(windowStart, 0));
        lock (state)
        {
            if (state.Window != windowStart)
            {
                state.Window = windowStart;
                state.Count = 0;
            }

            state.Count++;
            var retryAfter = (int)Math.Max(1, 60 - (now.ToUnixTimeSeconds() % 60));
            CleanupOccasionally(now);
            return new LinkSecurityRateLimitDecision(state.Count <= limitPerMinute, retryAfter);
        }
    }

    private void CleanupOccasionally(DateTimeOffset now)
    {
        var nowSeconds = now.ToUnixTimeSeconds();
        var next = Interlocked.Read(ref _nextCleanupTicks);
        if (nowSeconds < next || Interlocked.CompareExchange(ref _nextCleanupTicks, nowSeconds + 60, next) != next)
            return;
        var currentWindow = nowSeconds / 60;
        foreach (var pair in _local)
        {
            if (pair.Value.Window < currentWindow - 1)
                _local.TryRemove(pair.Key, out _);
        }
    }

    private async Task<IDatabase> GetDatabaseAsync(CancellationToken cancellationToken)
    {
        if (_multiplexer is { IsConnected: true })
            return _multiplexer.GetDatabase();

        await _connectGate.WaitAsync(cancellationToken);
        try
        {
            if (_multiplexer is { IsConnected: true })
                return _multiplexer.GetDatabase();
            var connectionString = _configuration["Tara:Link:RateLimit:Distributed:RedisConnectionString"]
                ?? throw new InvalidOperationException("Redis connection string is not configured.");
            var options = ConfigurationOptions.Parse(connectionString);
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

    private static string HashKey(string key)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(key));
        return Convert.ToHexString(bytes).ToLowerInvariant()[..32];
    }

    public async ValueTask DisposeAsync()
    {
        if (_multiplexer is not null)
        {
            await _multiplexer.CloseAsync();
            _multiplexer.Dispose();
        }

        _connectGate.Dispose();
    }

    private sealed class WindowState(long window, int count)
    {
        public long Window = window;
        public int Count = count;
    }
}
