using System.Collections.Concurrent;

namespace TARA.LinkResolver;

public interface ILinkRateLimiter
{
    LinkRateLimitDecision TryAcquire(string key, int limitPerMinute);
}

public sealed record LinkRateLimitDecision(bool Allowed, int RetryAfterSeconds);

/// <summary>Lightweight per-node fixed-window limiter; bounded key cleanup prevents unbounded memory growth.</summary>
public sealed class InMemoryLinkRateLimiter : ILinkRateLimiter
{
    private readonly ConcurrentDictionary<string, WindowState> _windows = new(StringComparer.Ordinal);
    private long _nextCleanupTicks;

    public LinkRateLimitDecision TryAcquire(string key, int limitPerMinute)
    {
        if (limitPerMinute <= 0)
            return new LinkRateLimitDecision(true, 0);

        var now = DateTimeOffset.UtcNow;
        var windowStart = now.ToUnixTimeSeconds() / 60;
        var state = _windows.GetOrAdd(key, _ => new WindowState(windowStart, 0));
        lock (state)
        {
            if (state.Window != windowStart)
            {
                state.Window = windowStart;
                state.Count = 0;
            }

            state.Count++;
            var retryAfter = (int)Math.Max(1, 60 - (now.ToUnixTimeSeconds() % 60));
            var allowed = state.Count <= limitPerMinute;
            CleanupOccasionally(now);
            return new LinkRateLimitDecision(allowed, retryAfter);
        }
    }

    private void CleanupOccasionally(DateTimeOffset now)
    {
        var nowTicks = now.ToUnixTimeSeconds();
        var next = Interlocked.Read(ref _nextCleanupTicks);
        if (nowTicks < next || Interlocked.CompareExchange(ref _nextCleanupTicks, nowTicks + 60, next) != next)
            return;

        var currentWindow = nowTicks / 60;
        foreach (var pair in _windows)
        {
            if (pair.Value.Window < currentWindow - 1)
                _windows.TryRemove(pair.Key, out _);
        }
    }

    private sealed class WindowState(long window, int count)
    {
        public long Window = window;
        public int Count = count;
    }
}
