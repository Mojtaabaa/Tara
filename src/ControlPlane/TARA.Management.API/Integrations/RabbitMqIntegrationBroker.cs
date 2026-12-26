namespace TARA.Management.API.Integrations;

/// <summary>
/// Publishes outbox events to RabbitMQ when enabled; otherwise falls back to logging broker.
/// </summary>
public sealed class RabbitMqIntegrationBroker(
    ILogger<RabbitMqIntegrationBroker> logger,
    RabbitMqPublisher publisher,
    LoggingIntegrationBroker fallback) : IIntegrationBroker
{
    private readonly object _gate = new();
    private readonly Dictionary<string, DateTime> _seen = new(StringComparer.Ordinal);

    public bool TryAccept(string dedupKey, TimeSpan cooldown)
    {
        if (!publisher.IsEnabled)
        {
            return fallback.TryAccept(dedupKey, cooldown);
        }

        lock (_gate)
        {
            if (_seen.TryGetValue(dedupKey, out var until) && until > DateTime.UtcNow)
            {
                return false;
            }

            _seen[dedupKey] = DateTime.UtcNow.Add(cooldown);
            return true;
        }
    }

    public async Task<bool> TryPublishAsync(string eventType, string payload, CancellationToken cancellationToken)
    {
        if (!publisher.IsEnabled)
        {
            return await fallback.TryPublishAsync(eventType, payload, cancellationToken);
        }

        var ok = await publisher.TryPublishAsync(eventType, payload, cancellationToken);
        if (ok)
        {
            logger.LogDebug("RabbitMQ published {EventType} ({Length} bytes).", eventType, payload.Length);
        }

        return ok;
    }
}