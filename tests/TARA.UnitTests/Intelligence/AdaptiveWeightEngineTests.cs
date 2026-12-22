using TARA.Intelligence;

namespace TARA.UnitTests.Intelligence;

public sealed class AdaptiveWeightEngineTests
{
    [Fact]
    public void Manual_override_wins_over_adaptive()
    {
        var weight = AdaptiveWeightEngine.ComputeEffectiveWeight(
            baselineWeight: 50,
            destinationLatencyMs: 200,
            clusterMedianLatencyMs: 100,
            minWeight: 1,
            maxWeight: 100,
            killSwitchActive: false,
            manualOverrideWeight: 80);
        Assert.Equal(80, weight);
    }

    [Fact]
    public void Kill_switch_keeps_baseline()
    {
        var weight = AdaptiveWeightEngine.ComputeEffectiveWeight(
            40,
            500,
            100,
            1,
            100,
            killSwitchActive: true,
            manualOverrideWeight: null);
        Assert.Equal(40, weight);
    }
}