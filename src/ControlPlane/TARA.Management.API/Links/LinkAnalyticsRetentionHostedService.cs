using TARA.Persistence.Links;

namespace TARA.Management.API.Links;

public sealed class LinkAnalyticsRetentionHostedService(
    IServiceProvider serviceProvider,
    IConfiguration configuration,
    ILogger<LinkAnalyticsRetentionHostedService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (configuration.GetValue("Tara:Link:Enabled", false) &&
                    configuration.GetValue("Tara:Link:Retention:Enabled", true))
                {
                    await using var scope = serviceProvider.CreateAsyncScope();
                    var leases = scope.ServiceProvider.GetRequiredService<LinkWorkerLeaseService>();
                    var token = await leases.TryAcquireAsync("link-analytics-retention", "global", TimeSpan.FromSeconds(600), stoppingToken);
                    if (token is not null)
                    {
                        try
                        {
                            var rollup = scope.ServiceProvider.GetRequiredService<LinkAnalyticsRollupService>();
                            var result = await rollup.RunRetentionAsync(null, stoppingToken);
                            if (result.RawEventsDeleted > 0 || result.HourlyStatsDeleted > 0 || result.DailyStatsDeleted > 0)
                            {
                                logger.LogInformation(
                                    "Link retention removed raw={Raw}, hourly={Hourly}, daily={Daily}, dimensions={Dimensions}.",
                                    result.RawEventsDeleted, result.HourlyStatsDeleted, result.DailyStatsDeleted, result.DimensionStatsDeleted);
                            }
                        }
                        finally
                        {
                            try { await leases.ReleaseAsync("link-analytics-retention", "global", token.Value, CancellationToken.None); } catch { }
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
                logger.LogWarning(ex, "Link analytics retention cycle failed.");
            }

            try
            {
                await Task.Delay(TimeSpan.FromHours(1), stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }
}
