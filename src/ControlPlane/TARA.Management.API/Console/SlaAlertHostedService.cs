using Microsoft.EntityFrameworkCore;
using TARA.Application.Console;
using TARA.Persistence;

namespace TARA.Management.API.Console;

public sealed class SlaAlertHostedService(
    IServiceScopeFactory scopeFactory,
    ILogger<SlaAlertHostedService> logger) : BackgroundService
{
    private readonly Dictionary<Guid, DateTime> _critSinceUtc = new();

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await EvaluateOnceAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogWarning(ex, "SLA alert evaluation failed.");
            }

            await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);
        }
    }

    private async Task EvaluateOnceAsync(CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var settingsService = scope.ServiceProvider.GetRequiredService<ConsoleSettingsService>();
        var settings = await settingsService.GetAsync(cancellationToken);
        var alert = settings.SlaAlert;
        if (!alert.Enabled || !alert.DispatchFromServer || string.IsNullOrWhiteSpace(alert.WebhookUrl))
        {
            _critSinceUtc.Clear();
            return;
        }

        var db = scope.ServiceProvider.GetRequiredService<TaraDbContext>();
        var envIds = await db.Environments.AsNoTracking().Select(e => e.Id).ToListAsync(cancellationToken);
        var snapshotBuilder = scope.ServiceProvider.GetRequiredService<OperatorDashboardSnapshotService>();
        var delivery = scope.ServiceProvider.GetRequiredService<SlaWebhookDelivery>();
        var stateStore = scope.ServiceProvider.GetRequiredService<SlaAlertDispatchStateStore>();
        var afterMinutes = Math.Clamp(alert.AlertAfterMinutes, 1, 1440);

        foreach (var envId in envIds)
        {
            OperatorDashboardSnapshot snapshot;
            try
            {
                snapshot = await snapshotBuilder.BuildAsync(envId, cancellationToken);
            }
            catch (KeyNotFoundException)
            {
                continue;
            }

            var thresholds = DashboardSlaRules.ResolveThresholds(settings, envId);
            var trigger = DashboardSlaRules.IsSlaWebhookTrigger(snapshot, thresholds);
            if (!trigger)
            {
                _critSinceUtc.Remove(envId);
                continue;
            }

            if (!_critSinceUtc.TryGetValue(envId, out var since))
            {
                _critSinceUtc[envId] = DateTime.UtcNow;
                continue;
            }

            if (DateTime.UtcNow - since < TimeSpan.FromMinutes(afterMinutes))
            {
                continue;
            }

            if (!await stateStore.TryClaimDailySlotAsync(envId, cancellationToken))
            {
                continue;
            }

            var payload = new
            {
                source = "tara-management-api",
                test = false,
                environmentId = envId,
                availabilityPercent = snapshot.AvailabilityPercent,
                latencyP95Ms = snapshot.LatencyP95Ms,
                inMaintenance = snapshot.InMaintenance,
                runtimeStale = snapshot.RuntimeStale,
                atUtc = DateTime.UtcNow,
            };

            var result = await delivery.SendAsync(
                alert.WebhookUrl!,
                payload,
                alert.WebhookSecret,
                cancellationToken);
            if (!result.Success)
            {
                logger.LogWarning(
                    "SLA webhook delivery failed for {EnvironmentId}: {Error} ({Attempts} attempts)",
                    envId,
                    result.Error,
                    result.Attempts);
            }
        }
    }
}