using Microsoft.AspNetCore.Http;
using TARA.Balancing;
using Yarp.ReverseProxy.Model;
using Yarp.ReverseProxy.Utilities;

namespace TARA.UnitTests.Balancing;

public class IpHashLoadBalancingPolicyTests
{
    [Fact]
    public void PickDestination_is_deterministic_for_same_client_ip()
    {
        var policy = new IpHashLoadBalancingPolicy();
        var cluster = new ClusterState("c1");
        var d1 = new DestinationState("d1");
        var d2 = new DestinationState("d2");
        var list = new[] { d1, d2 };

        var ctx1 = new DefaultHttpContext();
        ctx1.Connection.RemoteIpAddress = System.Net.IPAddress.Parse("203.0.113.10");
        var ctx2 = new DefaultHttpContext();
        ctx2.Connection.RemoteIpAddress = System.Net.IPAddress.Parse("203.0.113.10");

        var first = policy.PickDestination(ctx1, cluster, list);
        var second = policy.PickDestination(ctx2, cluster, list);

        Assert.NotNull(first);
        Assert.Same(first, second);
    }
}