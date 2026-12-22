using TARA.Contracts.Gateway;
using TARA.Gateway;

namespace TARA.UnitTests.Gateway;

public sealed class GatewayTrafficResolverTests
{
    [Fact]
    public void Resolve_prefers_tenant_specific_rule()
    {
        var policy = new GatewayRoutePolicy
        {
            TrafficRules =
            [
                new GatewayRouteTrafficSpec { TenantExternalKey = "a", RequestsPerMinute = 10 },
                new GatewayRouteTrafficSpec { RequestsPerMinute = 100 },
            ],
        };

        var resolved = GatewayTrafficResolver.Resolve(policy, "a");
        Assert.NotNull(resolved);
        Assert.Equal(10, resolved!.RequestsPerMinute);
    }

    [Fact]
    public void Resolve_falls_back_to_route_default_without_tenant()
    {
        var policy = new GatewayRoutePolicy
        {
            TrafficRules =
            [
                new GatewayRouteTrafficSpec { TenantExternalKey = "a", RequestsPerMinute = 10 },
                new GatewayRouteTrafficSpec { RequestsPerMinute = 100 },
            ],
        };

        var resolved = GatewayTrafficResolver.Resolve(policy, "b");
        Assert.NotNull(resolved);
        Assert.Equal(100, resolved!.RequestsPerMinute);
    }
}