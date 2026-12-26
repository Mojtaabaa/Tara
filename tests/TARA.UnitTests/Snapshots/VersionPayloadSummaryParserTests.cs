using TARA.Persistence.Snapshots;

namespace TARA.UnitTests.Snapshots;

public sealed class VersionPayloadSummaryParserTests
{
    [Fact]
    public void Parse_extracts_route_and_cluster_ids()
    {
        const string json = """
            {
              "ReverseProxy": {
                "Routes": { "route-a": {}, "route-b": {} },
                "Clusters": {
                  "lms": { "Destinations": { "d1": {}, "d2": {} } },
                  "api": { "Destinations": { "d1": {} } }
                }
              }
            }
            """;

        var summary = VersionPayloadSummaryParser.Parse(json);

        Assert.Equal(["route-a", "route-b"], summary.RouteIds);
        Assert.Equal(["api", "lms"], summary.ClusterIds);
        Assert.Equal(2, summary.DestinationCountsByCluster["lms"]);
        Assert.Equal(1, summary.DestinationCountsByCluster["api"]);
    }
}