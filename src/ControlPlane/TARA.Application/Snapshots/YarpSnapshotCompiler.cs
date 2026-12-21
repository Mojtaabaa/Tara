using System.Text.Json;
using System.Text.Json.Nodes;
using TARA.Contracts.Routing;

namespace TARA.Application.Snapshots;

public static class YarpSnapshotCompiler
{
    public static JsonObject CompileReverseProxy(
        JsonObject routes,
        IReadOnlyList<ClusterDto> clusters)
    {
        var clusterObjects = new JsonObject();
        foreach (var cluster in clusters.OrderBy(c => c.Id, StringComparer.Ordinal))
        {
            var enabledDestinations = cluster.Destinations.Where(d => d.Enabled).ToList();
            if (enabledDestinations.Count == 0)
            {
                throw new SnapshotValidationException(
                    [$"Cluster '{cluster.Id}' has no enabled destinations."]);
            }

            if (enabledDestinations.All(d => d.Draining))
            {
                throw new SnapshotValidationException(
                    [$"Cluster '{cluster.Id}' has no destinations accepting new traffic."]);
            }

            var destinations = new JsonObject();
            foreach (var destination in enabledDestinations.OrderBy(d => d.Id, StringComparer.Ordinal))
            {
                var metadata = new JsonObject
                {
                    ["Weight"] = destination.Weight.ToString(),
                };
                if (destination.Draining)
                {
                    metadata["TaraDrain"] = "true";
                }

                var node = new JsonObject
                {
                    ["Address"] = destination.Address.TrimEnd('/') + "/",
                    ["Metadata"] = metadata,
                };
                destinations[destination.Id] = node;
            }

            var clusterNode = new JsonObject
            {
                ["LoadBalancingPolicy"] = cluster.Policy,
                ["HealthCheck"] = BuildHealthCheck(cluster.Health),
                ["Destinations"] = destinations,
            };

            if (cluster.SessionAffinityEnabled)
            {
                clusterNode["SessionAffinity"] = new JsonObject
                {
                    ["Enabled"] = true,
                    ["Policy"] = "Cookie",
                    ["AffinityKeyName"] = "TARA.Affinity",
                    ["Cookie"] = new JsonObject
                    {
                        ["HttpOnly"] = true,
                        ["IsEssential"] = true,
                    },
                };
            }

            clusterObjects[cluster.Id] = clusterNode;
        }

        ValidateRouteClusterReferences(routes, clusterObjects);

        return new JsonObject
        {
            ["Routes"] = routes,
            ["Clusters"] = clusterObjects,
        };
    }

    private static JsonObject BuildHealthCheck(HealthPolicyDto health) =>
        new()
        {
            ["AvailableDestinationsPolicy"] = "TaraHealthyOnly",
            ["Active"] = new JsonObject
            {
                ["Enabled"] = true,
                ["Interval"] = $"00:00:{health.IntervalSec:00}",
                ["Timeout"] = $"00:00:{health.TimeoutSec:00}",
                ["Policy"] = "ConsecutiveFailures",
                ["Path"] = health.Path,
            },
            ["Passive"] = new JsonObject
            {
                ["Enabled"] = true,
                ["Policy"] = "TransportFailureRate",
                ["ReactivationPeriod"] = "00:01:00",
            },
        };

    private static void ValidateRouteClusterReferences(JsonObject routes, JsonObject clusters)
    {
        var errors = new List<string>();
        foreach (var route in routes)
        {
            if (route.Value is not JsonObject routeObject)
            {
                continue;
            }

            var clusterId = routeObject["ClusterId"]?.GetValue<string>();
            if (string.IsNullOrWhiteSpace(clusterId))
            {
                errors.Add($"Route '{route.Key}' is missing ClusterId.");
                continue;
            }

            if (!clusters.ContainsKey(clusterId))
            {
                errors.Add($"Route '{route.Key}' references unknown cluster '{clusterId}'.");
            }
        }

        if (errors.Count > 0)
        {
            throw new SnapshotValidationException(errors);
        }
    }
}