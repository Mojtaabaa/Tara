using System.Collections.Concurrent;

namespace TARA.Gateway;

public sealed class InMemoryGatewayRateLimiter : IGatewayRateLimiter
{
    private static readonly ConcurrentDictionary<string, RateCounter> Counters = new(StringComparer.Ordinal);

    public Task<GatewayRateLimitResult> TryAcquireAsync(string windowKey, int limitPerMinute, CancellationToken cancellationToken)
    {
        var counter = Counters.GetOrAdd(windowKey, _ => new RateCounter());
        var current = Interlocked.Increment(ref counter.Value);
        return Task.FromResult(new GatewayRateLimitResult(current <= limitPerMinute, RedisUnavailable: false));
    }

    private sealed class RateCounter
    {
        public int Value;
    }
}