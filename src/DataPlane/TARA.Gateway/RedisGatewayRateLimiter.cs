using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace TARA.Gateway;

public sealed class RedisGatewayRateLimiter(
    IOptions<TaraGatewayRateLimitOptions> options,
    ILogger<RedisGatewayRateLimiter> logger) : IGatewayRateLimiter, IAsyncDisposable
{
    private readonly SemaphoreSlim _connectGate = new(1, 1);
    private IConnectionMultiplexer? _multiplexer;

    public async Task<GatewayRateLimitResult> TryAcquireAsync(
        string windowKey,
        int limitPerMinute,
        CancellationToken cancellationToken)
    {
        try
        {
            var db = await GetDatabaseAsync(cancellationToken);
            var redisKey = $"tara:gw:rl:{windowKey}";
            var count = await db.StringIncrementAsync(redisKey);
            if (count == 1)
            {
                await db.KeyExpireAsync(redisKey, TimeSpan.FromMinutes(2));
            }

            return new GatewayRateLimitResult(count <= limitPerMinute, RedisUnavailable: false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Redis rate limit check failed for key {Key}.", windowKey);
            if (options.Value.FailClosedOnRedisError)
            {
                return new GatewayRateLimitResult(Allowed: false, RedisUnavailable: true);
            }

            return new GatewayRateLimitResult(Allowed: true, RedisUnavailable: true);
        }
    }

    private async Task<IDatabase> GetDatabaseAsync(CancellationToken cancellationToken)
    {
        if (_multiplexer is { IsConnected: true })
        {
            return _multiplexer.GetDatabase();
        }

        await _connectGate.WaitAsync(cancellationToken);
        try
        {
            if (_multiplexer is { IsConnected: true })
            {
                return _multiplexer.GetDatabase();
            }

            var connectionString = options.Value.RedisConnectionString;
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                throw new InvalidOperationException("Tara:Gateway:RateLimit:RedisConnectionString is not configured.");
            }

            _multiplexer = await ConnectionMultiplexer.ConnectAsync(connectionString);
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