using System.Text.Json.Nodes;
using TARA.Application.Snapshots;
using TARA.Contracts.Release;
using TARA.Contracts.Routing;

namespace TARA.UnitTests.Snapshots;

public sealed class CanaryClusterMergerTests
{
    [Fact]
    public void Apply_adds_canary_destinations_with_weight()
    {
        var routes = new JsonObject
        {
            ["path-service-b"] = new JsonObject { ["ClusterId"] = "cluster-api-b" },
        };
        var clusters = new List<ClusterDto>
        {
            new("cluster-api-b", "WeightedRoundRobin", new HealthPolicyDto(), [
                new DestinationDto("stable", "http://127.0.0.1:5002", 100, true),
            ]),
            new("cluster-api-b-canary", "WeightedRoundRobin", new HealthPolicyDto(), [
                new DestinationDto("canary", "http://127.0.0.1:5003", 100, true),
            ]),
        };
        var policies = new List<ReleasePolicyDto>
        {
            new(Guid.NewGuid(), "path-service-b", "cluster-api-b-canary", 20),
        };

        var merged = CanaryClusterMerger.Apply(clusters, routes, policies);
        var cluster = merged.Single(c => c.Id == "cluster-api-b");
        Assert.Contains(cluster.Destinations, d => d.Id.StartsWith("canary-", StringComparison.Ordinal));
    }
}