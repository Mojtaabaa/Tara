using Microsoft.AspNetCore.Http;
using TARA.Balancing;
using Yarp.ReverseProxy.Configuration;
using Yarp.ReverseProxy.Model;

namespace TARA.UnitTests.Balancing;

public class WeightedRoundRobinTests
{
    [Fact]
    public void Distribution_90_10_within_five_percent_tolerance()
    {
        var policy = new WeightedRoundRobinLoadBalancingPolicy();
        var cluster = new ClusterState("cluster-lb-wrr");
        var destinations = new List<DestinationState>
        {
            CreateDestination("mock-1", 90),
            CreateDestination("mock-2", 10),
        };

        var mock1 = 0;
        const int total = 1000;
        for (var i = 0; i < total; i++)
        {
            var picked = policy.PickDestination(new DefaultHttpContext(), cluster, destinations);
            if (picked!.DestinationId == "mock-1")
            {
                mock1++;
            }
        }

        var mock1Percent = mock1 * 100.0 / total;
        Assert.InRange(mock1Percent, 85, 95);
    }

    private static DestinationState CreateDestination(string id, int weight)
    {
        var model = new DestinationModel(new DestinationConfig
        {
            Address = $"http://127.0.0.1/{id}/",
            Metadata = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [DestinationWeight.MetadataKey] = weight.ToString(),
            },
        });

        return new DestinationState(id, model);
    }
}