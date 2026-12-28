using Microsoft.EntityFrameworkCore;
using TARA.Persistence;
using TARA.Management.API.Links;
using TARA.Persistence.Links;

namespace TARA.Management.API.Integrations;

public sealed class OutboxDispatcherHostedService(
    IServiceProvider serviceProvider,
    ILogger<OutboxDispatcherHostedService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await DispatchBatchAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Outbox dispatch loop failed.");
            }

            await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken);
        }
    }

    private async Task DispatchBatchAsync(CancellationToken cancellationToken)
    {
        await using var scope = serviceProvider.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TaraDbContext>();
        var broker = scope.ServiceProvider.GetRequiredService<IIntegrationBroker>();
        var webhooks = scope.ServiceProvider.GetService<LinkWebhookService>();
        var notifications = scope.ServiceProvider.GetService<LinkNotificationService>();

        var now = DateTime.UtcNow;
        var pending = await db.Outbox
            .Where(o => o.SentUtc == null && o.NextAttemptUtc <= now)
            .OrderBy(o => o.NextAttemptUtc)
            .Take(20)
            .ToListAsync(cancellationToken);

        foreach (var item in pending)
        {
            var dedupKey = $"{item.EventType}:{item.EventId:N}";
            if (!broker.TryAccept(dedupKey, TimeSpan.FromMinutes(1)))
            {
                continue;
            }

            var sent = await broker.TryPublishAsync(item.EventType, item.Payload, cancellationToken);
            try
            {
                if (webhooks is not null) await webhooks.FanoutFromOutboxAsync(item.EventId, item.EventType, item.Payload, cancellationToken);
                if (notifications is not null) await notifications.EnqueueFromOutboxAsync(item.EventId, item.EventType, item.Payload, cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Outbox Link fanout failed for {EventType}.", item.EventType);
            }
            item.Attempts += 1;
            if (sent)
            {
                item.SentUtc = DateTime.UtcNow;
            }
            else
            {
                item.NextAttemptUtc = DateTime.UtcNow.AddSeconds(Math.Min(300, 5 * item.Attempts));
                logger.LogInformation(
                    "Outbox event {EventType} deferred (attempt {Attempts}).",
                    item.EventType,
                    item.Attempts);
            }
        }

        if (pending.Count > 0)
        {
            await db.SaveChangesAsync(cancellationToken);
        }
    }
}

public interface IIntegrationBroker
{
    bool TryAccept(string dedupKey, TimeSpan cooldown);
    Task<bool> TryPublishAsync(string eventType, string payload, CancellationToken cancellationToken);
}

public sealed class LoggingIntegrationBroker(ILogger<LoggingIntegrationBroker> logger) : IIntegrationBroker
{
    private readonly object _gate = new();
    private readonly Dictionary<string, DateTime> _seen = new(StringComparer.Ordinal);

    public bool TryAccept(string dedupKey, TimeSpan cooldown)
    {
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
        logger.LogInformation("Outbox publish (stub) {EventType} length={Length}", eventType, payload.Length);
        return Task.FromResult(true);
    }
}