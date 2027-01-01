using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using TARA.Application.Abstractions;

namespace TARA.Persistence.Caching;

/// <summary>
/// Thread-safe in-memory cache-aside implementation with:
/// - per-key single-flight locking (stampede protection),
/// - absolute/sliding TTL,
/// - single-key, tag and prefix invalidation,
/// - tag/prefix generation checks preventing an in-flight fill from writing a stale value after invalidation,
/// - bounded entry count with opportunistic expired-entry cleanup.
/// </summary>
public sealed class MemoryAppCache : IAppCache
{
    private abstract class EntryBase
    {
        protected EntryBase(long expiresAtUtcTicks, long? slidingTicks, string[] tags)
        {
            ExpiresAtUtcTicks = expiresAtUtcTicks;
            SlidingTicks = slidingTicks;
            Tags = tags;
        }

        public long ExpiresAtUtcTicks;
        public long? SlidingTicks { get; }
        public string[] Tags { get; }
    }

    private sealed class EntryBox<T> : EntryBase
    {
        public EntryBox(T? value, long expiresAtUtcTicks, long? slidingTicks, string[] tags)
            : base(expiresAtUtcTicks, slidingTicks, tags)
        {
            Value = value;
        }

        public T? Value { get; }
    }

    private readonly TimeProvider _timeProvider;
    private readonly ILogger<MemoryAppCache> _logger;
    private readonly bool _enabled;
    private readonly int _maxEntries;
    private readonly ConcurrentDictionary<string, EntryBase> _entries = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, ConcurrentDictionary<string, byte>> _tagIndex = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, long> _tagVersions = new(StringComparer.Ordinal);
    private readonly KeyedAsyncLock _locks = new();
    private readonly object _indexGate = new();

    private long _prefixEpoch;
    private long _hits;
    private long _misses;
    private long _stampedeWaiters;
    private long _invalidations;
    private long _evictions;
    private long _errors;

    public MemoryAppCache(
        TimeProvider? timeProvider = null,
        ILogger<MemoryAppCache>? logger = null,
        bool enabled = true,
        int maxEntries = 10_000)
    {
        _timeProvider = timeProvider ?? TimeProvider.System;
        _logger = logger ?? NullLogger<MemoryAppCache>.Instance;
        _enabled = enabled;
        _maxEntries = Math.Max(16, maxEntries);
    }

    public bool Enabled => _enabled;

    public async Task<T?> GetOrCreateAsync<T>(
        string key,
        Func<CancellationToken, Task<T>> factory,
        CacheEntryOptions options,
        CancellationToken cancellationToken = default)
    {
        if (!_enabled)
            return await factory(cancellationToken).ConfigureAwait(false);

        if (TryGet<T>(key, out var cached))
            return cached;

        using var lease = await _locks.AcquireAsync(key, cancellationToken).ConfigureAwait(false);

        // Another caller may have filled the key while this caller waited for the per-key lock.
        if (TryGet<T>(key, out cached))
        {
            Interlocked.Increment(ref _stampedeWaiters);
            return cached;
        }

        Interlocked.Increment(ref _misses);

        // Capture invalidation generations before running the factory. If a tag/prefix is invalidated
        // while the factory is running, the result is returned to the caller but not written to cache.
        var tagVersions = options.Tags.Count == 0
            ? null
            : options.Tags.Distinct(StringComparer.Ordinal)
                .ToDictionary(tag => tag, GetTagVersion, StringComparer.Ordinal);
        var prefixEpoch = Volatile.Read(ref _prefixEpoch);

        T value;
        try
        {
            value = await factory(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Interlocked.Increment(ref _errors);
            _logger.LogDebug(ex, "Cache factory failed for key {CacheKey}; returning exception to caller.", key);
            throw;
        }

        if (cancellationToken.IsCancellationRequested)
            return value;

        if (value is null && !options.CacheNullValues)
            return value;

        var nowTicks = _timeProvider.GetUtcNow().UtcTicks;
        var ttlTicks = Math.Max(1, (long)(options.AbsoluteExpirationRelativeToNow.TotalMilliseconds * TimeSpan.TicksPerMillisecond));
        var expiresAt = nowTicks + ttlTicks;
        var slidingTicks = options.SlidingExpiration is { } sliding && sliding > TimeSpan.Zero
            ? (long?)(long)(sliding.TotalMilliseconds * TimeSpan.TicksPerMillisecond)
            : null;
        var tags = options.Tags.Distinct(StringComparer.Ordinal).ToArray();
        var box = new EntryBox<T>(value, expiresAt, slidingTicks, tags);

        lock (_indexGate)
        {
            if (Volatile.Read(ref _prefixEpoch) != prefixEpoch)
                return value;

            if (tagVersions is not null)
            {
                foreach (var pair in tagVersions)
                {
                    if (GetTagVersion(pair.Key) != pair.Value)
                        return value;
                }
            }

            _entries[key] = box;
            foreach (var tag in tags)
            {
                var keys = _tagIndex.GetOrAdd(tag, _ => new ConcurrentDictionary<string, byte>(StringComparer.Ordinal));
                keys[key] = 0;
            }

            TrimEntriesLocked(nowTicks);
        }

        return value;
    }

    public bool Remove(string key)
    {
        lock (_indexGate)
        {
            if (!_entries.TryRemove(key, out var entry))
                return false;

            RemoveFromTagIndexLocked(key, entry);
            Interlocked.Increment(ref _invalidations);
            return true;
        }
    }

    public int RemoveByTag(string tag)
    {
        if (!_enabled)
            return 0;

        lock (_indexGate)
        {
            // Increment version even if this tag had no indexed keys yet, so in-flight fills cannot publish stale data.
            _tagVersions[tag] = GetTagVersion(tag) + 1;

            if (!_tagIndex.TryRemove(tag, out var keys))
                return 0;

            var removed = 0;
            foreach (var key in keys.Keys)
            {
                if (_entries.TryRemove(key, out var entry))
                {
                    RemoveFromTagIndexLocked(key, entry);
                    removed++;
                }
            }

            if (removed > 0)
                Interlocked.Add(ref _invalidations, removed);
            return removed;
        }
    }

    public int RemoveByPrefix(string prefix)
    {
        if (!_enabled || string.IsNullOrEmpty(prefix))
            return 0;

        lock (_indexGate)
        {
            Interlocked.Increment(ref _prefixEpoch);
            var keys = _entries.Keys
                .Where(key => key.StartsWith(prefix, StringComparison.Ordinal))
                .ToArray();

            var removed = 0;
            foreach (var key in keys)
            {
                if (_entries.TryRemove(key, out var entry))
                {
                    RemoveFromTagIndexLocked(key, entry);
                    removed++;
                }
            }

            if (removed > 0)
                Interlocked.Add(ref _invalidations, removed);
            return removed;
        }
    }

    public CacheMetricsSnapshot GetMetrics() => new(
        Interlocked.Read(ref _hits),
        Interlocked.Read(ref _misses),
        Interlocked.Read(ref _stampedeWaiters),
        Interlocked.Read(ref _invalidations),
        Interlocked.Read(ref _evictions),
        Interlocked.Read(ref _errors),
        _entries.Count,
        _tagIndex.Count);

    private bool TryGet<T>(string key, out T? value)
    {
        value = default;
        if (!_entries.TryGetValue(key, out var raw))
            return false;

        if (raw is not EntryBox<T> box)
        {
            Interlocked.Increment(ref _errors);
            return false;
        }

        var nowTicks = _timeProvider.GetUtcNow().UtcTicks;
        if (box.ExpiresAtUtcTicks <= nowTicks)
        {
            Remove(key);
            Interlocked.Increment(ref _evictions);
            return false;
        }

        if (box.SlidingTicks is { } sliding)
            Interlocked.Exchange(ref box.ExpiresAtUtcTicks, nowTicks + sliding);

        Interlocked.Increment(ref _hits);
        value = box.Value;
        return true;
    }

    private long GetTagVersion(string tag) =>
        _tagVersions.TryGetValue(tag, out var version) ? version : 0;

    private void RemoveFromTagIndexLocked(string key, EntryBase entry)
    {
        foreach (var tag in entry.Tags)
        {
            if (!_tagIndex.TryGetValue(tag, out var keys))
                continue;

            keys.TryRemove(key, out _);
            if (keys.IsEmpty)
                _tagIndex.TryRemove(tag, out _);
        }
    }

    private void TrimEntriesLocked(long nowTicks)
    {
        if (_entries.Count <= _maxEntries)
            return;

        foreach (var pair in _entries)
        {
            if (pair.Value.ExpiresAtUtcTicks <= nowTicks && _entries.TryRemove(pair.Key, out var removed))
            {
                RemoveFromTagIndexLocked(pair.Key, removed);
                Interlocked.Increment(ref _evictions);
            }
        }

        if (_entries.Count <= _maxEntries)
            return;

        // Still over capacity: evict entries expiring soonest, bounded to avoid long write pauses.
        var excess = _entries.Count - _maxEntries;
        var candidates = _entries
            .Select(pair => (pair.Key, ExpiresAt: pair.Value.ExpiresAtUtcTicks))
            .OrderBy(pair => pair.ExpiresAt)
            .Take(excess)
            .ToArray();

        foreach (var candidate in candidates)
        {
            if (_entries.TryRemove(candidate.Key, out var removed))
            {
                RemoveFromTagIndexLocked(candidate.Key, removed);
                Interlocked.Increment(ref _evictions);
            }
        }
    }
}
