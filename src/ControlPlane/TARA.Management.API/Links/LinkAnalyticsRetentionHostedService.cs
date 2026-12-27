using Microsoft.Extensions.Options;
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
                if (configuration.GetValue("Tara:Link:Enabled", false))
                {
                    await using var scope = serviceProvider.CreateAsyncScope();
                    var analytics = scope.ServiceProvider.GetRequiredService<LinkAnalyticsService>();
                    var removed = await analytics.DeleteExpiredEventsAsync(stoppingToken);
                    if (removed > 0)
                        logger.LogInformation("Removed {Count} expired link analytics events.", removed);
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
