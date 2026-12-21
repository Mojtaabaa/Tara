using System.Text.Json.Nodes;
using TARA.Application.Snapshots;
using TARA.Contracts.Routing;

namespace TARA.UnitTests.Snapshots;

public class DisabledDestinationTests
{
    [Fact]
    public void Disabled_destinations_excluded_from_compiled_snapshot()
    {
        var routes = new JsonObject
        {
            ["r1"] = new JsonObject { ["ClusterId"] = "c1" },
        };

        var clusters = new[]
        {
            new ClusterDto(
                "c1",
                "RoundRobin",
                new HealthPolicyDto(),
                [
                    new DestinationDto("up", "http://127.0.0.1:5101/", 100, true),
                    new DestinationDto("down", "http://127.0.0.1:5102/", 100, false),
                ]),
        };

        var compiled = YarpSnapshotCompiler.CompileReverseProxy(routes, clusters);
        var destinations = compiled["Clusters"]!["c1"]!["Destinations"]!.AsObject();

        Assert.True(destinations.ContainsKey("up"));
        Assert.False(destinations.ContainsKey("down"));
    }

    [Fact]
    public void All_destinations_disabled_rejects_publish()
    {
        var routes = new JsonObject { ["r1"] = new JsonObject { ["ClusterId"] = "c1" } };
        var clusters = new[]
        {
            new ClusterDto(
                "c1",
                "RoundRobin",
                new HealthPolicyDto(),
                [new DestinationDto("down", "http://127.0.0.1:5102/", 100, false)]),
        };

        Assert.Throws<SnapshotValidationException>(() =>
            YarpSnapshotCompiler.CompileReverseProxy(routes, clusters));
    }
}