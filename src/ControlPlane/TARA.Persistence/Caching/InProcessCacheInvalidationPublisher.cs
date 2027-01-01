using TARA.Application.Abstractions;

namespace TARA.Persistence.Caching;

/// <summary>
/// Default local-instance invalidation dispatcher. In a multi-instance deployment, decorate or
/// replace this with a durable outbox/bus publisher that also broadcasts to every instance.
/// </summary>
public sealed class InProcessCacheInvalidationPublisher(IAppCache cache) : ICacheInvalidationPublisher
{
    public Task PublishAsync(CacheInvalidationMessage message, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        foreach (var key in message.Keys)
            cache.Remove(key);

        foreach (var tag in message.Tags)
            cache.RemoveByTag(tag);

        foreach (var prefix in message.Prefixes)
            cache.RemoveByPrefix(prefix);

        return Task.CompletedTask;
    }
}
