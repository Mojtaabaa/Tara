using Microsoft.EntityFrameworkCore;
using TARA.Persistence;
using TARA.Persistence.Links;

namespace TARA.Management.API.Links;

public sealed class LinkWebhookDeliveryHostedService(
    IServiceScopeFactory scopeFactory,
    IConfiguration configuration,
    ILogger<LinkWebhookDeliveryHostedService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (configuration.GetValue("Tara:Link:Enabled", false) &&
                    configuration.GetValue("Tara:Link:Enterprise:Enabled", false) &&
                    configuration.GetValue("Tara:Link:Enterprise:WebhooksEnabled", false))
                {
                    await using var scope = scopeFactory.CreateAsyncScope();
                    var service = scope.ServiceProvider.GetRequiredService<LinkWebhookService>();
                    await service.ProcessDueDeliveriesAsync(configuration.GetValue("Tara:Link:Webhooks:WorkerBatchSize", 20), stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex) { logger.LogWarning(ex, "Webhook delivery cycle failed."); }
            try { await Task.Delay(TimeSpan.FromSeconds(Math.Clamp(configuration.GetValue("Tara:Link:Webhooks:WorkerIntervalSeconds", 2), 1, 60)), stoppingToken); }
            catch (OperationCanceledException) { break; }
        }
    }
}

public sealed class LinkNotificationHostedService(
    IServiceScopeFactory scopeFactory,
    IConfiguration configuration,
    ILogger<LinkNotificationHostedService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (configuration.GetValue("Tara:Link:Enabled", false) &&
                    configuration.GetValue("Tara:Link:Enterprise:Enabled", false) &&
                    configuration.GetValue("Tara:Link:Enterprise:NotificationsEnabled", false))
                {
                    await using var scope = scopeFactory.CreateAsyncScope();
                    var service = scope.ServiceProvider.GetRequiredService<LinkNotificationService>();
                    await service.ProcessDueNotificationsAsync(configuration.GetValue("Tara:Link:Notifications:WorkerBatchSize", 20), stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex) { logger.LogWarning(ex, "Notification delivery cycle failed."); }
            try { await Task.Delay(TimeSpan.FromSeconds(Math.Clamp(configuration.GetValue("Tara:Link:Notifications:WorkerIntervalSeconds", 2), 1, 60)), stoppingToken); }
            catch (OperationCanceledException) { break; }
        }
    }
}

public sealed class LinkScheduledReportHostedService(
    IServiceScopeFactory scopeFactory,
    IConfiguration configuration,
    ILogger<LinkScheduledReportHostedService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (configuration.GetValue("Tara:Link:Enabled", false) &&
                    configuration.GetValue("Tara:Link:Enterprise:Enabled", false) &&
                    configuration.GetValue("Tara:Link:Enterprise:ScheduledReportsEnabled", false))
                {
                    await using var scope = scopeFactory.CreateAsyncScope();
                    var service = scope.ServiceProvider.GetRequiredService<LinkScheduledReportService>();
                    await service.ProcessDueReportsAsync(configuration.GetValue("Tara:Link:ScheduledReports:WorkerBatchSize", 10), stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex) { logger.LogWarning(ex, "Scheduled report cycle failed."); }
            try { await Task.Delay(TimeSpan.FromSeconds(Math.Clamp(configuration.GetValue("Tara:Link:ScheduledReports:WorkerIntervalSeconds", 30), 2, 600)), stoppingToken); }
            catch (OperationCanceledException) { break; }
        }
    }
}

public sealed class LinkLifecycleAutomationHostedService(
    IServiceScopeFactory scopeFactory,
    IConfiguration configuration,
    ILogger<LinkLifecycleAutomationHostedService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (configuration.GetValue("Tara:Link:Enabled", false) &&
                    configuration.GetValue("Tara:Link:Enterprise:Enabled", false) &&
                    configuration.GetValue("Tara:Link:Enterprise:AutomationEnabled", false))
                {
                    await using var scope = scopeFactory.CreateAsyncScope();
                    var db = scope.ServiceProvider.GetRequiredService<TaraDbContext>();
                    var automation = scope.ServiceProvider.GetRequiredService<LinkAutomationService>();
                    var envIds = await db.Environments.AsNoTracking().Select(e => e.Id).ToListAsync(stoppingToken);
                    foreach (var envId in envIds)
                    {
                        if (stoppingToken.IsCancellationRequested) break;
                        await automation.RunOnceAsync(envId, stoppingToken);
                    }
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex) { logger.LogWarning(ex, "Lifecycle automation cycle failed."); }
            try { await Task.Delay(TimeSpan.FromSeconds(Math.Clamp(configuration.GetValue("Tara:Link:Automation:WorkerIntervalSeconds", 300), 5, 86400)), stoppingToken); }
            catch (OperationCanceledException) { break; }
        }
    }
}
