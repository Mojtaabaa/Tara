using TARA.Persistence.Snapshots;

namespace TARA.UnitTests.Snapshots;

public sealed class ConfigurationVersionCompareTests
{
    [Fact]
    public void Compare_detects_route_and_cluster_changes()
    {
        var left = VersionPayloadSummaryParser.Parse("""
            {
              "ReverseProxy": {
                "Routes": { "r1": {} },
                "Clusters": { "a": { "Destinations": { "d1": {} } } }
              }
            }
            """);

        var right = VersionPayloadSummaryParser.Parse("""
            {
              "ReverseProxy": {
                "Routes": { "r1": {}, "r2": {} },
                "Clusters": {
                  "a": { "Destinations": { "d1": {}, "d2": {} } },
                  "b": { "Destinations": { "d1": {} } }
                }
              }
            }
            """);

        var routesAdded = right.RouteIds.Except(left.RouteIds).ToList();
        var clustersAdded = right.ClusterIds.Except(left.ClusterIds).ToList();

        Assert.Equal(["r2"], routesAdded);
        Assert.Equal(["b"], clustersAdded);
        Assert.Equal(1, left.DestinationCountsByCluster["a"]);
        Assert.Equal(2, right.DestinationCountsByCluster["a"]);
    }
}