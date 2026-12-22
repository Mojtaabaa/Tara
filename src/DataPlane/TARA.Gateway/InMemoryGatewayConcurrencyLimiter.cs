using System.Collections.Concurrent;

namespace TARA.Gateway;

public sealed class InMemoryGatewayConcurrencyLimiter : IGatewayConcurrencyLimiter
{
    private readonly ConcurrentDictionary<string, InflightBucket> _buckets = new(StringComparer.Ordinal);

    public Task<GatewayConcurrencyAcquireResult> TryAcquireAsync(
        string key,
        int maxConcurrent,
        int maxQueueDepth,
        CancellationToken cancellationToken)
    {
        if (maxConcurrent <= 0)
        {
            return Task.FromResult(GatewayConcurrencyAcquireResult.AllowedLease(NoopRelease.Instance));
        }

        var capacity = maxConcurrent + Math.Max(0, maxQueueDepth);
        var bucket = _buckets.GetOrAdd(key, static _ => new InflightBucket());
        return Task.FromResult(bucket.TryEnter(capacity));
    }

    private sealed class InflightBucket
    {
        private int _inflight;

        public GatewayConcurrencyAcquireResult TryEnter(int capacity)
        {
            while (true)
            {
                var current = Volatile.Read(ref _inflight);
                if (current >= capacity)
                {
                    return GatewayConcurrencyAcquireResult.Shed();
                }

                if (Interlocked.CompareExchange(ref _inflight, current + 1, current) == current)
                {
                    return GatewayConcurrencyAcquireResult.AllowedLease(new ReleaseHandle(this));
                }
            }
        }

        private void Release() => Interlocked.Decrement(ref _inflight);

        private sealed class ReleaseHandle(InflightBucket bucket) : IDisposable
        {
            private int _disposed;

            public void Dispose()
            {
                if (Interlocked.Exchange(ref _disposed, 1) != 0)
                {
                    return;
                }

                bucket.Release();
            }
        }
    }

    private sealed class NoopRelease : IDisposable
    {
        public static readonly NoopRelease Instance = new();
        public void Dispose() { }
    }
}