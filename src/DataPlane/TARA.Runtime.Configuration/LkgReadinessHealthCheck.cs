using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace TARA.Runtime.Configuration;

public sealed class LkgReadinessHealthCheck(TaraProxyConfigProvider provider) : IHealthCheck
{
    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        if (provider.HasValidLkg)
        {
            return Task.FromResult(
                HealthCheckResult.Healthy($"LKG version {provider.ActiveVersion} loaded."));
        }

        return Task.FromResult(
            HealthCheckResult.Unhealthy("No valid LKG snapshot is loaded."));
    }
}