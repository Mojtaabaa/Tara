using Microsoft.AspNetCore.Http;
using TARA.Balancing;
using Yarp.ReverseProxy.Model;

namespace TARA.UnitTests.Balancing;

public class ConsistentHashLoadBalancingPolicyTests
{
    [Fact]
    public void PickDestination_stays_stable_when_one_destination_removed()
    {
        var policy = new ConsistentHashLoadBalancingPolicy();
        var cluster = new ClusterState("c1");
        var d1 = new DestinationState("alpha");
        var d2 = new DestinationState("beta");
        var d3 = new DestinationState("gamma");

        var ctx = new DefaultHttpContext();
        ctx.Request.Headers["X-Tara-Consistent-Hash-Key"] = "user-42";

        var pickFull = policy.PickDestination(ctx, cluster, new[] { d1, d2, d3 });
        var pickReduced = policy.PickDestination(ctx, cluster, new[] { d1, d3 });

        Assert.NotNull(pickFull);
        Assert.NotNull(pickReduced);
        if (pickFull!.DestinationId is "alpha" or "gamma")
        {
            Assert.Equal(pickFull.DestinationId, pickReduced!.DestinationId);
        }
    }
}