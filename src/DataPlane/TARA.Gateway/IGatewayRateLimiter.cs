namespace TARA.Gateway;

public interface IGatewayRateLimiter
{
    Task<GatewayRateLimitResult> TryAcquireAsync(string windowKey, int limitPerMinute, CancellationToken cancellationToken);
}

public readonly record struct GatewayRateLimitResult(bool Allowed, bool RedisUnavailable);