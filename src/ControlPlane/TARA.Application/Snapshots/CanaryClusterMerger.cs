using System.Text.Json.Nodes;
using TARA.Contracts.Release;
using TARA.Contracts.Routing;

namespace TARA.Application.Snapshots;

public static class CanaryClusterMerger
{
    public static IReadOnlyList<ClusterDto> Apply(
        IReadOnlyList<ClusterDto> clusters,
        JsonObject routes,
        IReadOnlyList<ReleasePolicyDto> releasePolicies)
    {
        if (releasePolicies.Count == 0)
        {
            return clusters;
        }

        var routeCluster = ResolveRouteClusters(routes);
        var map = clusters.ToDictionary(c => c.Id, StringComparer.OrdinalIgnoreCase);

        foreach (var policy in releasePolicies)
        {
            if (policy.CanaryWeightPercent <= 0)
            {
                continue;
            }

            if (!routeCluster.TryGetValue(policy.RouteId, out var stableClusterId))
            {
                continue;
            }

            if (!map.TryGetValue(stableClusterId, out var stable) ||
                !map.TryGetValue(policy.CanaryClusterId, out var canary))
            {
                continue;
            }

            var canaryShare = Math.Clamp(policy.CanaryWeightPercent, 0, 100) / 100.0;
            var stableShare = 1.0 - canaryShare;
            var merged = new List<DestinationDto>();

            foreach (var destination in stable.Destinations.Where(d => d.Enabled && !d.Draining))
            {
                merged.Add(destination with
                {
                    Weight = Math.Max(1, (int)Math.Round(destination.Weight * stableShare * 100, MidpointRounding.AwayFromZero)),
                });
            }

            foreach (var destination in canary.Destinations.Where(d => d.Enabled && !d.Draining))
            {
                merged.Add(new DestinationDto(
                    $"canary-{destination.Id}",
                    destination.Address,
                    Math.Max(1, (int)Math.Round(destination.Weight * canaryShare * 100, MidpointRounding.AwayFromZero)),
                    destination.Enabled,
                    destination.Draining));
            }

            if (merged.Count == 0)
            {
                continue;
            }

            map[stableClusterId] = stable with { Destinations = merged };
        }

        return map.Values.OrderBy(c => c.Id, StringComparer.Ordinal).ToList();
    }

    private static Dictionary<string, string> ResolveRouteClusters(JsonObject routes)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var pair in routes)
        {
            if (pair.Value is not JsonObject routeObject)
            {
                continue;
            }

            var clusterId = routeObject["ClusterId"]?.GetValue<string>();
            if (!string.IsNullOrWhiteSpace(clusterId))
            {
                result[pair.Key] = clusterId;
            }
        }

        return result;
    }
}