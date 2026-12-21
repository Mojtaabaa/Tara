using TARA.Health.ProbeReporting;
using Yarp.ReverseProxy.Configuration;
using Yarp.ReverseProxy.Health;
using Yarp.ReverseProxy.Model;

namespace TARA.UnitTests.Health;

public class TaraYarpDestinationHealthCollectorTests
{
    [Fact]
    public void MapDestinationHealth_active_unhealthy_returns_unhealthy()
    {
        var health = new DestinationHealthState { Active = DestinationHealth.Unhealthy };
        var status = TaraYarpDestinationHealthCollector.MapDestinationHealth(
            health,
            new() { Active = new() { Enabled = true } });

        Assert.Equal(TARA.Contracts.Health.DestinationRuntimeStatuses.Unhealthy, status);
    }

    [Fact]
    public void MapDestinationHealth_active_healthy_returns_healthy()
    {
        var health = new DestinationHealthState { Active = DestinationHealth.Healthy };
        var status = TaraYarpDestinationHealthCollector.MapDestinationHealth(
            health,
            new() { Active = new() { Enabled = true } });

        Assert.Equal(TARA.Contracts.Health.DestinationRuntimeStatuses.Healthy, status);
    }
}