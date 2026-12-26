using System.Text.Json.Nodes;
using TARA.Application.Snapshots;
using TARA.Contracts.Routing;

namespace TARA.UnitTests;

public sealed class YarpRouteCompilerTests
{
    [Fact]
    public void ToJsonObject_builds_match_and_transform()
    {
        var routes = new List<RouteDto>
        {
            new("r1", "cluster-a", "/api/{**catch-all}", ["api.local"], 1, "/api"),
        };

        var json = YarpRouteCompiler.ToJsonObject(routes);
        var r1 = json["r1"] as JsonObject;
        Assert.NotNull(r1);
        Assert.Equal("cluster-a", r1!["ClusterId"]!.GetValue<string>());
        var match = r1["Match"] as JsonObject;
        Assert.Equal("/api/{**catch-all}", match!["Path"]!.GetValue<string>());
        var hosts = match["Hosts"] as JsonArray;
        Assert.Single(hosts!);
        var transforms = r1["Transforms"] as JsonArray;
        Assert.NotNull(transforms);
    }
}