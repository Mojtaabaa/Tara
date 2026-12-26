using TARA.Management.API.Analytics;

namespace TARA.Management.API.Analytics;

public sealed class AnalyticsRollupHostedService(
    IServiceProvider services,
    IConfiguration configuration,
    ILogger<AnalyticsRollupHostedService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!configuration.GetValue("Tara:Analytics:HistoryEnabled", true))
        {
            return;
        }

        var intervalSeconds = configuration.GetValue("Tara:Analytics:HistoryPollSeconds", 300);
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(Math.Max(60, intervalSeconds)));

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using var scope = services.CreateAsyncScope();
                var rollup = scope.ServiceProvider.GetRequiredService<AnalyticsRollupService>();
                var count = await rollup.CaptureForAllEnvironmentsAsync(stoppingToken);
                if (count > 0)
                {
                    logger.LogDebug("Stored analytics rollup snapshots for {EnvironmentCount} environments.", count);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Analytics rollup capture failed.");
            }
        }
    }
}