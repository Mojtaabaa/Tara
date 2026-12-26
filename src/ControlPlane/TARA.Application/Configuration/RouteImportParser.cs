using System.Text.Json.Nodes;
using TARA.Contracts.Routing;

namespace TARA.Application.Configuration;

public static class RouteImportParser
{
    public static IReadOnlyList<CreateRouteRequest> Parse(JsonObject routes)
    {
        var list = new List<CreateRouteRequest>();
        foreach (var pair in routes)
        {
            if (pair.Value is not JsonObject node)
            {
                continue;
            }

            var clusterId = node["ClusterId"]?.GetValue<string>();
            var path = node["Match"] is JsonObject match
                ? match["Path"]?.GetValue<string>()
                : null;
            if (string.IsNullOrWhiteSpace(clusterId) || string.IsNullOrWhiteSpace(path))
            {
                continue;
            }

            var hosts = new List<string>();
            if (node["Match"] is JsonObject matchObj && matchObj["Hosts"] is JsonArray hostsArr)
            {
                foreach (var h in hostsArr)
                {
                    var value = h?.GetValue<string>();
                    if (!string.IsNullOrWhiteSpace(value))
                    {
                        hosts.Add(value.Trim());
                    }
                }
            }

            var order = node["Order"]?.GetValue<int>() ?? 0;
            string? prefix = null;
            if (node["Transforms"] is JsonArray transforms)
            {
                foreach (var t in transforms)
                {
                    if (t is JsonObject tobj &&
                        tobj.TryGetPropertyValue("PathRemovePrefix", out var prefixNode))
                    {
                        prefix = prefixNode?.GetValue<string>();
                        break;
                    }
                }
            }

            list.Add(new CreateRouteRequest(
                pair.Key,
                clusterId.Trim(),
                path.Trim(),
                hosts,
                order,
                prefix));
        }

        return list;
    }
}