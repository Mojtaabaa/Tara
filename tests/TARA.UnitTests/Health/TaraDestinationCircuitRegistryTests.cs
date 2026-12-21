using Microsoft.Extensions.Options;
using TARA.Health.CircuitBreaker;

namespace TARA.UnitTests.Health;

public class TaraDestinationCircuitRegistryTests
{
    [Fact]
    public void Opens_after_threshold_failures_and_closes_after_cooldown()
    {
        var registry = new TaraDestinationCircuitRegistry(Options.Create(new TaraCircuitBreakerOptions
        {
            Enabled = true,
            FailureThreshold = 3,
            CooldownSeconds = 60,
        }));

        registry.RecordFailure("dest-a");
        registry.RecordFailure("dest-a");
        Assert.False(registry.IsOpen("dest-a"));

        registry.RecordFailure("dest-a");
        Assert.True(registry.IsOpen("dest-a"));

        registry.RecordSuccess("dest-a");
        Assert.False(registry.IsOpen("dest-a"));
    }

    [Fact]
    public void Disabled_breaker_never_opens()
    {
        var registry = new TaraDestinationCircuitRegistry(Options.Create(new TaraCircuitBreakerOptions
        {
            Enabled = false,
            FailureThreshold = 1,
            CooldownSeconds = 60,
        }));

        registry.RecordFailure("dest-a");
        Assert.False(registry.IsOpen("dest-a"));
    }
}