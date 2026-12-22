using TARA.Contracts.Health;
using TARA.Contracts.Nodes;
using TARA.Health.CircuitBreaker;
using TARA.Health.OutlierDetection;
using Yarp.ReverseProxy;
using Yarp.ReverseProxy.Configuration;
using Yarp.ReverseProxy.Health;
using Yarp.ReverseProxy.Model;

namespace TARA.Health.ProbeReporting;

public sealed class TaraYarpDestinationHealthCollector(
    IProxyConfigProvider configProvider,
    IProxyStateLookup stateLookup,
    TaraDestinationCircuitRegistry circuitRegistry,
    TaraDestinationOutlierRegistry outlierRegistry)
{
    public IReadOnlyList<DestinationProbeReportDto> Collect()
    {
        var config = configProvider.GetConfig();
        var results = new List<DestinationProbeReportDto>();

        foreach (var cluster in config.Clusters)
        {
            if (!stateLookup.TryGetCluster(cluster.ClusterId, out var clusterState) || clusterState is null)
            {
                continue;
            }

            foreach (var pair in clusterState.Destinations)
            {
                var destination = pair.Value;
                var status = MapDestinationHealth(destination.Health, cluster.HealthCheck);
                if (circuitRegistry.IsOpen(destination.DestinationId))
                {
                    status = DestinationRuntimeStatuses.CircuitOpen;
                }
                else if (outlierRegistry.IsEjected(destination.DestinationId))
                {
                    status = DestinationRuntimeStatuses.OutlierEjected;
                }

                results.Add(new DestinationProbeReportDto(cluster.ClusterId, destination.DestinationId, status));
            }
        }

        return results;
    }

    public static string MapDestinationHealth(
        DestinationHealthState health,
        HealthCheckConfig? healthCheck)
    {
        var activeEnabled = healthCheck?.Active?.Enabled == true;
        var passiveEnabled = healthCheck?.Passive?.Enabled == true;

        if (health.Active == DestinationHealth.Unhealthy ||
            (passiveEnabled && health.Passive == DestinationHealth.Unhealthy))
        {
            return DestinationRuntimeStatuses.Unhealthy;
        }

        if (activeEnabled && health.Active == DestinationHealth.Healthy)
        {
            return DestinationRuntimeStatuses.Healthy;
        }

        if (!activeEnabled && health.Passive == DestinationHealth.Healthy)
        {
            return DestinationRuntimeStatuses.Healthy;
        }

        return DestinationRuntimeStatuses.Unknown;
    }
}