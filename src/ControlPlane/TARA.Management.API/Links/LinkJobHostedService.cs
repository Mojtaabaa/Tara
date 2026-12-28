using TARA.Persistence.Links;

namespace TARA.Management.API.Links;

public sealed class LinkJobHostedService(
    IServiceProvider serviceProvider,
    IConfiguration configuration,
    ILogger<LinkJobHostedService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (configuration.GetValue("Tara:Link:Enabled", false) &&
                    configuration.GetValue("Tara:Link:Bulk:Enabled", false) &&
                    configuration.GetValue("Tara:Link:Jobs:WorkerEnabled", true))
                {
                    await using var scope = serviceProvider.CreateAsyncScope();
                    var service = scope.ServiceProvider.GetRequiredService<LinkImportExportService>();
                    await service.ProcessNextAsync(stoppingToken);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Link bulk job worker cycle failed.");
            }

            try
            {
                await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }
}

public sealed class LinkAnalyticsRollupHostedService(
    IServiceProvider serviceProvider,
    IConfiguration configuration,
    ILogger<LinkAnalyticsRollupHostedService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (configuration.GetValue("Tara:Link:Enabled", false) &&
                    configuration.GetValue("Tara:Link:Analytics:RollupsEnabled", true))
                {
                    await using var scope = serviceProvider.CreateAsyncScope();
                    var leases = scope.ServiceProvider.GetRequiredService<LinkWorkerLeaseService>();
                    var token = await leases.TryAcquireAsync("link-analytics-rollup", "global", TimeSpan.FromSeconds(120), stoppingToken);
                    if (token is not null)
                    {
                        try
                        {
                            var rollup = scope.ServiceProvider.GetRequiredService<LinkAnalyticsRollupService>();
                            var processed = await rollup.RollupRecentAsync(72, stoppingToken);
                            if (processed > 0)
                                logger.LogDebug("Link analytics rollup processed {Count} events.", processed);
                        }
                        finally
                        {
                            try { await leases.ReleaseAsync("link-analytics-rollup", "global", token.Value, CancellationToken.None); } catch { }
                        }
                    }
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Link analytics rollup cycle failed.");
            }

            try
            {
                var seconds = Math.Clamp(configuration.GetValue("Tara:Link:Analytics:RollupIntervalSeconds", 60), 10, 3600);
                await Task.Delay(TimeSpan.FromSeconds(seconds), stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }
}
