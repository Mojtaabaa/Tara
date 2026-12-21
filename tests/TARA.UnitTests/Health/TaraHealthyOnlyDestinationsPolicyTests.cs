using TARA.Health;
using Yarp.ReverseProxy.Model;

namespace TARA.UnitTests.Health;

public class TaraHealthyOnlyDestinationsPolicyTests
{
    [Fact]
    public void Excludes_unknown_when_active_health_enabled()
    {
        Assert.False(TaraHealthyOnlyDestinationsPolicy.IsEligible(
            DestinationHealth.Unknown,
            DestinationHealth.Unknown,
            activeEnabled: true,
            passiveEnabled: false));

        Assert.True(TaraHealthyOnlyDestinationsPolicy.IsEligible(
            DestinationHealth.Healthy,
            DestinationHealth.Unknown,
            activeEnabled: true,
            passiveEnabled: false));
    }

    [Fact]
    public void Excludes_unhealthy_destinations()
    {
        Assert.False(TaraHealthyOnlyDestinationsPolicy.IsEligible(
            DestinationHealth.Unhealthy,
            DestinationHealth.Unknown,
            activeEnabled: true,
            passiveEnabled: false));
    }
}