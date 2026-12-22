namespace TARA.Management.API.Integrations;

/// <summary>
/// Optional RabbitMQ publisher stub — real broker wiring is environment-specific (P3-07).
/// Failures do not affect the Management API request path; outbox retries apply.
/// </summary>
public sealed class RabbitMqIntegrationBroker(
    IConfiguration configuration,
    ILogger<RabbitMqIntegrationBroker> logger,
    LoggingIntegrationBroker fallback) : IIntegrationBroker
{
    private readonly object _gate = new();
    private readonly Dictionary<string, DateTime> _seen = new(StringComparer.Ordinal);

    public bool TryAccept(string dedupKey, TimeSpan cooldown)
    {
        if (!configuration.GetValue("Tara:Integrations:RabbitMq:Enabled", false))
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

    public Task<bool> TryPublishAsync(string eventType, string payload, CancellationToken cancellationToken)
    {
        if (!configuration.GetValue("Tara:Integrations:RabbitMq:Enabled", false))
        {
            return fallback.TryPublishAsync(eventType, payload, cancellationToken);
        }

        var exchange = configuration["Tara:Integrations:RabbitMq:Exchange"] ?? "tara.events";
        logger.LogInformation(
            "RabbitMQ publish (stub) exchange={Exchange} event={EventType} length={Length}",
            exchange,
            eventType,
            payload.Length);
        return Task.FromResult(true);
    }
}