using System.Text.Json;

namespace TARA.Persistence.Snapshots;

public static class VersionPayloadSummaryParser
{
    public sealed record Summary(
        IReadOnlyList<string> RouteIds,
        IReadOnlyList<string> ClusterIds,
        IReadOnlyDictionary<string, int> DestinationCountsByCluster);

    public static Summary Parse(string payloadJson)
    {
        if (string.IsNullOrWhiteSpace(payloadJson))
        {
            return new Summary([], [], new Dictionary<string, int>());
        }

        using var doc = JsonDocument.Parse(payloadJson);
        if (!doc.RootElement.TryGetProperty("ReverseProxy", out var reverseProxy))
        {
            return new Summary([], [], new Dictionary<string, int>());
        }

        var routeIds = new List<string>();
        if (reverseProxy.TryGetProperty("Routes", out var routes) && routes.ValueKind == JsonValueKind.Object)
        {
            foreach (var prop in routes.EnumerateObject())
            {
                routeIds.Add(prop.Name);
            }
        }

        var clusterIds = new List<string>();
        var destCounts = new Dictionary<string, int>(StringComparer.Ordinal);
        if (reverseProxy.TryGetProperty("Clusters", out var clusters) && clusters.ValueKind == JsonValueKind.Object)
        {
            foreach (var cluster in clusters.EnumerateObject())
            {
                clusterIds.Add(cluster.Name);
                var count = 0;
                if (cluster.Value.TryGetProperty("Destinations", out var destinations)
                    && destinations.ValueKind == JsonValueKind.Object)
                {
                    count = destinations.EnumerateObject().Count();
                }

                destCounts[cluster.Name] = count;
            }
        }

        routeIds.Sort(StringComparer.Ordinal);
        clusterIds.Sort(StringComparer.Ordinal);
        return new Summary(routeIds, clusterIds, destCounts);
    }
}