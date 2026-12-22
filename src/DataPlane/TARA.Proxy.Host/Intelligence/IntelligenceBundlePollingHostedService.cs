using System.Net.Http.Json;
using TARA.Balancing;
using TARA.Contracts.Intelligence;

namespace TARA.Proxy.Host.Intelligence;

public sealed class IntelligenceBundlePollingHostedService(
    IntelligenceRuntimeStore runtime,
    IConfiguration configuration,
    IHttpClientFactory httpClientFactory,
    ILogger<IntelligenceBundlePollingHostedService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var section = configuration.GetSection("Tara:Intelligence");
        var pollSeconds = Math.Clamp(section.GetValue("PollSeconds", 15), 5, 300);
        var environmentId = section.GetValue<Guid?>("EnvironmentId");
        var managementBase = section.GetValue<string>("ManagementBaseUri");
        if (environmentId is null || string.IsNullOrWhiteSpace(managementBase))
        {
            return;
        }

        var apiKey = section.GetValue<string>("BundleApiKey");
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(pollSeconds));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                var client = httpClientFactory.CreateClient();
                var uri = new Uri(
                    new Uri(managementBase.TrimEnd('/') + "/"),
                    $"api/v1/environments/{environmentId:D}/intelligence/runtime-bundle");
                using var request = new HttpRequestMessage(HttpMethod.Get, uri);
                if (!string.IsNullOrWhiteSpace(apiKey))
                {
                    request.Headers.TryAddWithoutValidation("X-Tara-Intelligence-Key", apiKey);
                }

                using var response = await client.SendAsync(request, stoppingToken);
                if (!response.IsSuccessStatusCode)
                {
                    continue;
                }

                var bundle = await response.Content.ReadFromJsonAsync<IntelligenceRuntimeBundleDto>(stoppingToken);
                if (bundle is not null)
                {
                    runtime.ApplyBundle(bundle);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogDebug(ex, "Intelligence bundle poll failed.");
            }
        }
    }
}