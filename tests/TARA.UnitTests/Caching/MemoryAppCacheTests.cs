using TARA.Application.Abstractions;
using TARA.Persistence.Caching;

namespace TARA.UnitTests.Caching;

public sealed class MemoryAppCacheTests
{
    private static readonly CacheEntryOptions DefaultOptions = new()
    {
        AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5),
    };

    [Fact]
    public async Task Caches_hits_and_supports_key_tag_and_prefix_invalidation()
    {
        var cache = new MemoryAppCache();
        var calls = 0;

        Task<int> Factory(CancellationToken _) => Task.FromResult(++calls);

        var key1 = await cache.GetOrCreateAsync("sample:key:1", Factory, new CacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5),
            Tags = ["env:a", "list"],
        });
        var key1Again = await cache.GetOrCreateAsync("sample:key:1", Factory, new CacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5),
            Tags = ["env:a", "list"],
        });

        Assert.Equal(1, key1);
        Assert.Equal(1, key1Again);
        Assert.Equal(1, calls);

        Assert.True(cache.Remove("sample:key:1"));
        Assert.Equal(2, await cache.GetOrCreateAsync("sample:key:1", Factory, DefaultOptions));

        await cache.GetOrCreateAsync("sample:key:2", Factory, new CacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5),
            Tags = ["env:b"],
        });
        Assert.Equal(1, cache.RemoveByTag("env:b"));
        var before = calls;
        await cache.GetOrCreateAsync("sample:key:2", Factory, DefaultOptions);
        Assert.Equal(before + 1, calls);

        await cache.GetOrCreateAsync("prefix:a:1", Factory, DefaultOptions);
        await cache.GetOrCreateAsync("prefix:a:2", Factory, DefaultOptions);
        await cache.GetOrCreateAsync("prefix:b:1", Factory, DefaultOptions);
        Assert.Equal(2, cache.RemoveByPrefix("prefix:a:"));
        var afterPrefix = calls;
        await cache.GetOrCreateAsync("prefix:a:1", Factory, DefaultOptions);
        await cache.GetOrCreateAsync("prefix:b:1", Factory, DefaultOptions);
        Assert.Equal(afterPrefix + 1, calls);

        var metrics = cache.GetMetrics();
        Assert.True(metrics.Hits >= 1);
        Assert.True(metrics.Misses >= 1);
        Assert.True(metrics.Invalidations >= 4);
    }

    [Fact]
    public async Task Concurrent_misses_for_same_key_execute_factory_once()
    {
        var cache = new MemoryAppCache();
        var calls = 0;
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        async Task<string> Factory(CancellationToken _)
        {
            Interlocked.Increment(ref calls);
            started.TrySetResult();
            await gate.Task;
            return "value";
        }

        var tasks = Enumerable.Range(0, 12)
            .Select(_ => cache.GetOrCreateAsync("stampede:key", Factory, DefaultOptions))
            .ToArray();

        await started.Task;
        gate.SetResult();
        var results = await Task.WhenAll(tasks);

        Assert.Equal(1, calls);
        Assert.All(results, result => Assert.Equal("value", result));
    }

    [Fact]
    public async Task Tag_invalidation_during_inflight_fill_prevents_stale_write()
    {
        var cache = new MemoryAppCache();
        var calls = 0;
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        async Task<string> SlowFactory(CancellationToken _)
        {
            Interlocked.Increment(ref calls);
            started.TrySetResult();
            await release.Task;
            return "stale";
        }

        var inflight = cache.GetOrCreateAsync(
            "race:key",
            SlowFactory,
            new CacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5),
                Tags = ["race"],
            });

        await started.Task;
        cache.RemoveByTag("race");
        release.SetResult();

        Assert.Equal("stale", await inflight);
        Assert.Equal("fresh", await cache.GetOrCreateAsync("race:key", _ => Task.FromResult("fresh"), DefaultOptions));
        Assert.Equal(1, calls); // stale fill was returned to caller but not written to cache
    }

    [Fact]
    public async Task Null_cache_policy_and_expiration_are_honored()
    {
        var clock = new ManualTimeProvider(new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.Zero));
        var cache = new MemoryAppCache(clock);
        var calls = 0;

        Task<string?> NullFactory(CancellationToken _)
        {
            calls++;
            return Task.FromResult<string?>(null);
        }

        Assert.Null(await cache.GetOrCreateAsync("nullable", NullFactory, new CacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(1),
            CacheNullValues = true,
        }));
        Assert.Null(await cache.GetOrCreateAsync("nullable", NullFactory, new CacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(1),
            CacheNullValues = true,
        }));
        Assert.Equal(1, calls);

        var notCachedCalls = 0;
        Assert.Null(await cache.GetOrCreateAsync("no-null", _ =>
        {
            notCachedCalls++;
            return Task.FromResult<string?>(null);
        }, new CacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(1),
            CacheNullValues = false,
        }));
        Assert.Null(await cache.GetOrCreateAsync("no-null", _ =>
        {
            notCachedCalls++;
            return Task.FromResult<string?>(null);
        }, new CacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(1),
            CacheNullValues = false,
        }));
        Assert.Equal(2, notCachedCalls);

        var expiringCalls = 0;
        Assert.Equal(1, await cache.GetOrCreateAsync("expiring", _ => Task.FromResult(++expiringCalls), new CacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(10),
        }));
        clock.Advance(TimeSpan.FromSeconds(11));
        Assert.Equal(2, await cache.GetOrCreateAsync("expiring", _ => Task.FromResult(++expiringCalls), new CacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(10),
        }));
    }

    [Fact]
    public async Task Disabled_cache_bypasses_storage_and_invalidation_publisher_dispatches_all_modes()
    {
        var disabled = new MemoryAppCache(enabled: false);
        var calls = 0;
        for (var i = 0; i < 2; i++)
            await disabled.GetOrCreateAsync("k", _ => Task.FromResult(++calls), DefaultOptions);
        Assert.Equal(2, calls);
        Assert.False(disabled.Remove("k"));

        var cache = new MemoryAppCache();
        await cache.GetOrCreateAsync("inv:key", _ => Task.FromResult("v"), DefaultOptions);
        await cache.GetOrCreateAsync("inv:tagged", _ => Task.FromResult("v"), new CacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(1),
            Tags = ["tag"],
        });
        await cache.GetOrCreateAsync("inv:prefix:1", _ => Task.FromResult("v"), DefaultOptions);

        var publisher = new InProcessCacheInvalidationPublisher(cache);
        await publisher.PublishAsync(new CacheInvalidationMessage
        {
            Keys = ["inv:key"],
            Tags = ["tag"],
            Prefixes = ["inv:prefix:"],
        });

        Assert.Equal(0, cache.GetMetrics().EntryCount);
    }

    private sealed class ManualTimeProvider(DateTimeOffset start) : TimeProvider
    {
        private DateTimeOffset _now = start;
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance(TimeSpan delta) => _now = _now.Add(delta);
    }
}
