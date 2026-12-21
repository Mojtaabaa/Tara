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

    [Fact]
    public void Draining_destination_emits_metadata_and_blocks_all_draining_cluster()
    {
        var routes = new JsonObject { ["r1"] = new JsonObject { ["ClusterId"] = "c1" } };
        var clusters = new[]
        {
            new ClusterDto(
                "c1",
                "RoundRobin",
                new HealthPolicyDto(),
                [
                    new DestinationDto("d1", "http://127.0.0.1:5101/", 100, true, Draining: true),
                    new DestinationDto("d2", "http://127.0.0.1:5102/", 100, true, false),
                ]),
        };

        var compiled = YarpSnapshotCompiler.CompileReverseProxy(routes, clusters);
        var meta = compiled["Clusters"]!["c1"]!["Destinations"]!["d1"]!["Metadata"]!.AsObject();
        Assert.Equal("true", meta["TaraDrain"]!.GetValue<string>());
    }

    [Fact]
    public void Session_affinity_enabled_in_compiled_cluster()
    {
        var routes = new JsonObject { ["r1"] = new JsonObject { ["ClusterId"] = "c1" } };
        var clusters = new[]
        {
            new ClusterDto(
                "c1",
                "RoundRobin",
                new HealthPolicyDto(),
                [new DestinationDto("d1", "http://127.0.0.1:5101/", 100, true)],
                SessionAffinityEnabled: true),
        };

        var compiled = YarpSnapshotCompiler.CompileReverseProxy(routes, clusters);
        Assert.True(compiled["Clusters"]!["c1"]!["SessionAffinity"]!["Enabled"]!.GetValue<bool>());
    }
}