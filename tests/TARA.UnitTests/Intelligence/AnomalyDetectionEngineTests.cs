using TARA.Contracts.Intelligence;
using TARA.Intelligence;

namespace TARA.UnitTests.Intelligence;

public sealed class AnomalyDetectionEngineTests
{
    [Fact]
    public void Replay_flags_outlier()
    {
        var samples = Enumerable.Range(0, 20)
            .Select(i => new AnomalyReplayPoint(i == 19 ? 1000 : 10, DateTime.UtcNow.AddMinutes(-i)))
            .ToList();
        var result = AnomalyDetectionEngine.Replay(samples, zThreshold: 3);
        Assert.NotEmpty(result.Flags);
    }
}