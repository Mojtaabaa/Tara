using System.Text.Json;
using System.Text.Json.Nodes;
using TARA.Common.Sandbox;
using TARA.Contracts.Routing;

namespace TARA.Application.Snapshots;

public static class SandboxRouteTemplateProvider
{
    public static JsonObject LoadDevelopmentRoutes(string proxyAppFolderName = "TARA.Proxy.Host")
    {
        var developmentPath = Path.Combine(
            SandboxPathResolver.GetAppConfigurationDirectory(proxyAppFolderName),
            "appsettings.Development.json");

        if (!File.Exists(developmentPath))
        {
            throw new FileNotFoundException(
                $"Development route template not found at '{developmentPath}'.",
                developmentPath);
        }

        using var stream = File.OpenRead(developmentPath);
        using var document = JsonDocument.Parse(stream);
        if (!document.RootElement.TryGetProperty("ReverseProxy", out var reverseProxy) ||
            !reverseProxy.TryGetProperty("Routes", out var routes))
        {
            throw new InvalidOperationException(
                $"File '{developmentPath}' does not contain ReverseProxy.Routes.");
        }

        var node = JsonNode.Parse(routes.GetRawText()) as JsonObject
            ?? throw new InvalidOperationException("ReverseProxy.Routes must be a JSON object.");

        return node;
    }

    public static IReadOnlyList<ClusterDto> LoadDevelopmentClustersFallback(string proxyAppFolderName = "TARA.Proxy.Host")
    {
        var developmentPath = Path.Combine(
            SandboxPathResolver.GetAppConfigurationDirectory(proxyAppFolderName),
            "appsettings.Development.json");

        if (!File.Exists(developmentPath))
        {
            return [];
        }

        using var stream = File.OpenRead(developmentPath);
        using var document = JsonDocument.Parse(stream);
        if (!document.RootElement.TryGetProperty("ReverseProxy", out var reverseProxy) ||
            !reverseProxy.TryGetProperty("Clusters", out var clustersElement))
        {
            return [];
        }

        var result = new List<ClusterDto>();
        foreach (var clusterProperty in clustersElement.EnumerateObject())
        {
            var policy = clusterProperty.Value.TryGetProperty("LoadBalancingPolicy", out var policyElement)
                ? policyElement.GetString() ?? "RoundRobin"
                : "RoundRobin";

            var destinations = new List<DestinationDto>();
            if (clusterProperty.Value.TryGetProperty("Destinations", out var destinationsElement))
            {
                foreach (var destinationProperty in destinationsElement.EnumerateObject())
                {
                    var address = destinationProperty.Value.GetProperty("Address").GetString()
                        ?? throw new InvalidOperationException("Destination address missing.");
                    var weight = 100;
                    if (destinationProperty.Value.TryGetProperty("Metadata", out var metadata) &&
                        metadata.TryGetProperty("Weight", out var weightNode) &&
                        int.TryParse(weightNode.GetString(), out var parsed))
                    {
                        weight = parsed;
                    }

                    destinations.Add(new DestinationDto(destinationProperty.Name, address, weight, true));
                }
            }

            if (destinations.Count > 0)
            {
                result.Add(new ClusterDto(clusterProperty.Name, policy, new HealthPolicyDto(), destinations));
            }
        }

        return result;
    }
}