using TARA.Health.CircuitBreaker;
using TARA.Health.OutlierDetection;
using Yarp.ReverseProxy.Configuration;
using Yarp.ReverseProxy.Health;
using Yarp.ReverseProxy.Model;

namespace TARA.Health;

/// <summary>
/// Excludes <see cref="DestinationHealth.Unhealthy"/> and <see cref="DestinationHealth.Unknown"/>
/// when active health checks are enabled on the cluster (SRS P1-06).
/// </summary>
public sealed class TaraHealthyOnlyDestinationsPolicy(
    TaraDestinationCircuitRegistry circuits,
    TaraDestinationOutlierRegistry outliers)
    : IAvailableDestinationsPolicy
{
    public string Name => "TaraHealthyOnly";

    public IReadOnlyList<DestinationState> GetAvailalableDestinations(
        ClusterConfig cluster,
        IReadOnlyList<DestinationState> allDestinations)
    {
        var activeEnabled = cluster.HealthCheck?.Active?.Enabled == true;
        var passiveEnabled = cluster.HealthCheck?.Passive?.Enabled == true;
        var available = new List<DestinationState>(allDestinations.Count);

        foreach (var destination in allDestinations)
        {
            if (IsDraining(destination))
            {
                continue;
            }

            if (circuits.IsOpen(destination.DestinationId))
            {
                continue;
            }

            if (outliers.IsEjected(destination.DestinationId))
            {
                continue;
            }

            var health = destination.Health;
            if (!IsEligible(health.Active, health.Passive, activeEnabled, passiveEnabled))
            {
                continue;
            }

            available.Add(destination);
        }

        return available;
    }

    private static bool IsDraining(DestinationState destination)
    {
        var metadata = destination.Model.Config.Metadata;
        return metadata is not null
            && metadata.TryGetValue("TaraDrain", out var value)
            && string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsEligible(
        DestinationHealth active,
        DestinationHealth passive,
        bool activeEnabled,
        bool passiveEnabled)
    {
        if (active == DestinationHealth.Unhealthy)
        {
            return false;
        }

        if (passiveEnabled && passive == DestinationHealth.Unhealthy)
        {
            return false;
        }

        if (activeEnabled && active != DestinationHealth.Healthy)
        {
            return false;
        }

        return true;
    }
}