using System.Text.Json;
using System.Text.Json.Nodes;
using TARA.Contracts.Routing;

namespace TARA.Application.Snapshots;

public static class YarpRouteCompiler
{
    public static JsonObject ToJsonObject(IReadOnlyList<RouteDto> routes)
    {
        var root = new JsonObject();
        foreach (var route in routes.OrderBy(r => r.Order).ThenBy(r => r.Id, StringComparer.Ordinal))
        {
            root[route.Id] = BuildRouteNode(route);
        }

        return root;
    }

    public static RouteDto MapRecord(
        string routeId,
        string clusterId,
        string matchPath,
        string? matchHostsJson,
        int order,
        string? transformsJson)
    {
        var hosts = ParseHosts(matchHostsJson);
        var prefix = ParsePathRemovePrefix(transformsJson);
        return new RouteDto(routeId, clusterId, matchPath, hosts, order, prefix);
    }

    private static JsonObject BuildRouteNode(RouteDto route)
    {
        var match = new JsonObject
        {
            ["Path"] = route.MatchPath,
        };
        if (route.MatchHosts.Count > 0)
        {
            var hosts = new JsonArray();
            foreach (var host in route.MatchHosts.OrderBy(h => h, StringComparer.OrdinalIgnoreCase))
            {
                hosts.Add(host);
            }

            match["Hosts"] = hosts;
        }

        var node = new JsonObject
        {
            ["ClusterId"] = route.ClusterId,
            ["Match"] = match,
            ["Order"] = route.Order,
        };

        if (!string.IsNullOrWhiteSpace(route.PathRemovePrefix))
        {
            node["Transforms"] = new JsonArray
            {
                new JsonObject { ["PathRemovePrefix"] = route.PathRemovePrefix.Trim() },
            };
        }

        return node;
    }

    private static IReadOnlyList<string> ParseHosts(string? matchHostsJson)
    {
        if (string.IsNullOrWhiteSpace(matchHostsJson))
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<string[]>(matchHostsJson)?
                       .Where(h => !string.IsNullOrWhiteSpace(h))
                       .Select(h => h.Trim())
                       .Distinct(StringComparer.OrdinalIgnoreCase)
                       .ToArray()
                   ?? [];
        }
        catch (JsonException)
        {
            return matchHostsJson
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
        }
    }

    private static string? ParsePathRemovePrefix(string? transformsJson)
    {
        if (string.IsNullOrWhiteSpace(transformsJson))
        {
            return null;
        }

        try
        {
            var arr = JsonNode.Parse(transformsJson) as JsonArray;
            if (arr is null)
            {
                return null;
            }

            foreach (var item in arr)
            {
                if (item is JsonObject obj &&
                    obj.TryGetPropertyValue("PathRemovePrefix", out var prefixNode))
                {
                    return prefixNode?.GetValue<string>();
                }
            }
        }
        catch (JsonException)
        {
            return null;
        }

        return null;
    }

    public static string? SerializeHosts(IReadOnlyList<string>? hosts)
    {
        if (hosts is null || hosts.Count == 0)
        {
            return null;
        }

        var cleaned = hosts
            .Where(h => !string.IsNullOrWhiteSpace(h))
            .Select(h => h.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        return cleaned.Length == 0 ? null : JsonSerializer.Serialize(cleaned);
    }

    public static string? SerializeTransforms(string? pathRemovePrefix)
    {
        if (string.IsNullOrWhiteSpace(pathRemovePrefix))
        {
            return null;
        }

        return JsonSerializer.Serialize(new[]
        {
            new Dictionary<string, string> { ["PathRemovePrefix"] = pathRemovePrefix.Trim() },
        });
    }
}