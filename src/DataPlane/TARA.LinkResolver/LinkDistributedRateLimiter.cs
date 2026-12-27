using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace TARA.LinkResolver;

public sealed record LinkDistributedRateLimitDecision(bool Allowed, int RetryAfterSeconds, bool Unavailable = false);

public interface ILinkDistributedRateLimiter
{
    bool IsEnabled { get; }
    Task<LinkDistributedRateLimitDecision> TryAcquireAsync(string key, int limitPerMinute, bool failOpen, CancellationToken cancellationToken);
}

/// <summary>
/// Optional Redis distributed fixed-window limiter. Only used when a link explicitly configures a
/// distributed rate policy; ordinary links never depend on Redis. Failure is fail-closed unless the
/// link explicitly opts into fail-open and the environment allows it.
/// </summary>
public sealed class RedisLinkDistributedRateLimiter : ILinkDistributedRateLimiter, IAsyncDisposable
{
    private readonly SemaphoreSlim _connectGate = new(1, 1);
    private readonly IOptions<LinkResolverOptions> _options;
    private readonly ILogger<RedisLinkDistributedRateLimiter> _logger;
    private IConnectionMultiplexer? _multiplexer;

    public RedisLinkDistributedRateLimiter(IOptions<LinkResolverOptions> options, ILogger<RedisLinkDistributedRateLimiter> logger)
    {
        _options = options;
        _logger = logger;
    }

    public bool IsEnabled =>
        _options.Value.RateLimit.DistributedEnabled &&
        !string.IsNullOrWhiteSpace(_options.Value.RateLimit.RedisConnectionString);

    public async Task<LinkDistributedRateLimitDecision> TryAcquireAsync(
        string key,
        int limitPerMinute,
        bool failOpen,
        CancellationToken cancellationToken)
    {
        if (limitPerMinute <= 0)
            return new LinkDistributedRateLimitDecision(true, 0);

        var retryAfter = (int)Math.Max(1, 60 - (DateTimeOffset.UtcNow.ToUnixTimeSeconds() % 60));
        if (!IsEnabled)
            return failOpen
                ? new LinkDistributedRateLimitDecision(true, 0, Unavailable: true)
                : new LinkDistributedRateLimitDecision(false, retryAfter, Unavailable: true);

        try
        {
            var db = await GetDatabaseAsync(cancellationToken);
            var window = DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 60;
            var redisKey = $"tara:lnk:rl:{key}:{window}";
            var count = await db.StringIncrementAsync(redisKey);
            if (count == 1)
                await db.KeyExpireAsync(redisKey, TimeSpan.FromSeconds(120));
            return new LinkDistributedRateLimitDecision(count <= limitPerMinute, retryAfter);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "Redis link rate limit unavailable.");
            return failOpen
                ? new LinkDistributedRateLimitDecision(true, 0, Unavailable: true)
                : new LinkDistributedRateLimitDecision(false, retryAfter, Unavailable: true);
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
            var connectionString = _options.Value.RateLimit.RedisConnectionString
                ?? throw new InvalidOperationException("Redis connection string is not configured.");
            var config = ConfigurationOptions.Parse(connectionString);
            config.AbortOnConnectFail = false;
            config.ConnectTimeout = Math.Clamp(_options.Value.RateLimit.DistributedTimeoutMs, 100, 10_000);
            config.SyncTimeout = config.ConnectTimeout;
            _multiplexer = await ConnectionMultiplexer.ConnectAsync(config);
            return _multiplexer.GetDatabase();
        }
        finally
        {
            _connectGate.Release();
        }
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
}
