using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;

namespace TARA.Runtime.Configuration;

public sealed class ProxyReadinessHealthCheck(
    TaraProxyConfigProvider provider,
    TaraGracefulDrainState drainState,
    IHostEnvironment environment) : IHealthCheck
{
    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        if (drainState.IsDraining)
        {
            return Task.FromResult(HealthCheckResult.Unhealthy("Proxy is draining for shutdown."));
        }

        if (environment.IsDevelopment())
        {
            return Task.FromResult(HealthCheckResult.Healthy("Development readiness (drain-only gate)."));
        }

        if (provider.HasValidLkg)
        {
            return Task.FromResult(
                HealthCheckResult.Healthy($"LKG version {provider.ActiveVersion} loaded."));
        }

        return Task.FromResult(
            HealthCheckResult.Unhealthy("No valid LKG snapshot is loaded."));
    }
}