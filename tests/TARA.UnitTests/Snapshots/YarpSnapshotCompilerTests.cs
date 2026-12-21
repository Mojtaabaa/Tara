using System.Text.Json.Nodes;
using TARA.Application.Snapshots;
using TARA.Contracts.Routing;

namespace TARA.UnitTests.Snapshots;

public class YarpSnapshotCompilerTests
{
    [Fact]
    public void Rejects_route_with_missing_cluster()
    {
        var routes = new JsonObject
        {
            ["missing-cluster"] = new JsonObject { ["ClusterId"] = "ghost" },
        };

        var clusters = new[]
        {
            new ClusterDto(
                "cluster-lb-rr",
                "RoundRobin",
                new HealthPolicyDto(),
                [new DestinationDto("mock-1", "http://127.0.0.1:5101/", 100, true)]),
        };

        var ex = Assert.Throws<SnapshotValidationException>(() =>
            YarpSnapshotCompiler.CompileReverseProxy(routes, clusters));
        Assert.Contains(ex.Errors, e => e.Contains("ghost"));
    }
}