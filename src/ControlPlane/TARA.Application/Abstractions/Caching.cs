namespace TARA.Application.Abstractions;

public sealed record CacheEntryOptions
{
    public TimeSpan AbsoluteExpirationRelativeToNow { get; init; } = TimeSpan.FromMinutes(5);
    public TimeSpan? SlidingExpiration { get; init; }
    public IReadOnlyList<string> Tags { get; init; } = [];
    public bool CacheNullValues { get; init; } = true;
}

public sealed record CacheMetricsSnapshot(
    long Hits,
    long Misses,
    long StampedeWaiters,
    long Invalidations,
    long Evictions,
    long Errors,
    int EntryCount,
    int TagCount);

/// <summary>
/// Cache-aside abstraction with stampede protection and key/tag/prefix invalidation.
/// Implementations must never make cache failures fatal to the caller.
/// </summary>
public interface IAppCache
{
    bool Enabled { get; }

    Task<T?> GetOrCreateAsync<T>(
        string key,
        Func<CancellationToken, Task<T>> factory,
        CacheEntryOptions options,
        CancellationToken cancellationToken = default);

    bool Remove(string key);
    int RemoveByTag(string tag);
    int RemoveByPrefix(string prefix);
    CacheMetricsSnapshot GetMetrics();
}

/// <summary>
/// Centralized cache key/tag namespace helpers to avoid cross-environment or cross-feature collisions.
/// </summary>
public static class CacheTags
{
    public const string Environments = "environments";
    public const string ConsoleSettings = "console:settings";

    public static string Environment(Guid environmentId) => $"env:{environmentId:N}";
    public static string EnvironmentClusters(Guid environmentId) => $"env:{environmentId:N}:clusters";
    public static string EnvironmentRoutes(Guid environmentId) => $"env:{environmentId:N}:routes";
    public static string EnvironmentHealth(Guid environmentId) => $"env:{environmentId:N}:health";
    public static string EnvironmentAnalytics(Guid environmentId) => $"env:{environmentId:N}:analytics";
}

public sealed record CacheInvalidationMessage
{
    public IReadOnlyList<string> Keys { get; init; } = [];
    public IReadOnlyList<string> Tags { get; init; } = [];
    public IReadOnlyList<string> Prefixes { get; init; } = [];
    public string? Aggregate { get; init; }
    public string? EntityId { get; init; }
    public long Version { get; init; }
    public DateTimeOffset OccurredUtc { get; init; } = DateTimeOffset.UtcNow;
}

/// <summary>
/// Explicit cache invalidation dispatcher. The default implementation invalidates the local
/// instance and can be decorated later with a durable outbox/bus backplane for web farms.
/// </summary>
public interface ICacheInvalidationPublisher
{
    Task PublishAsync(CacheInvalidationMessage message, CancellationToken cancellationToken = default);
}
