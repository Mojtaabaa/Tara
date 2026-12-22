using Microsoft.Extensions.Options;
using TARA.Health.OutlierDetection;

namespace TARA.UnitTests.Health;

public class TaraDestinationOutlierRegistryTests
{
    [Fact]
    public void ShouldEject_when_error_rate_exceeds_threshold()
    {
        var window = new Queue<(bool Success, long LatencyMs)>();
        for (var i = 0; i < 5; i++)
        {
            window.Enqueue((false, 10));
        }

        var cfg = new TaraOutlierDetectionOptions
        {
            MinRequestCount = 5,
            ErrorRateThreshold = 0.5,
        };

        Assert.True(TaraDestinationOutlierRegistry.ShouldEject(window, cfg));
    }

    [Fact]
    public void RecordOutcome_ejects_destination_after_failure_burst()
    {
        var registry = new TaraDestinationOutlierRegistry(Options.Create(new TaraOutlierDetectionOptions
        {
            WindowSize = 10,
            MinRequestCount = 5,
            ErrorRateThreshold = 0.5,
            EjectionSeconds = 60,
        }));

        for (var i = 0; i < 5; i++)
        {
            registry.RecordOutcome("dest-1", success: false, latencyMs: 5);
        }

        Assert.True(registry.IsEjected("dest-1"));
    }

    [Fact]
    public void RecordOutcome_does_not_eject_below_min_samples()
    {
        var registry = new TaraDestinationOutlierRegistry(Options.Create(new TaraOutlierDetectionOptions
        {
            MinRequestCount = 5,
            ErrorRateThreshold = 0.5,
        }));

        registry.RecordOutcome("dest-1", success: false, latencyMs: 5);
        registry.RecordOutcome("dest-1", success: false, latencyMs: 5);

        Assert.False(registry.IsEjected("dest-1"));
    }
}