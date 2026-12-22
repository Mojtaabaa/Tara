using TARA.Contracts.Intelligence;

namespace TARA.Intelligence;

public static class AnomalyDetectionEngine
{
    public static AnomalyReplayResultDto Replay(IReadOnlyList<AnomalyReplayPoint> samples, double zThreshold)
    {
        if (samples.Count == 0)
        {
            return new AnomalyReplayResultDto(0, 0, 0, Array.Empty<AnomalyFlagDto>());
        }

        zThreshold = Math.Max(0.5, zThreshold);
        var values = samples.Select(s => s.Value).ToArray();
        var mean = values.Average();
        var variance = values.Sum(v => (v - mean) * (v - mean)) / values.Length;
        var stdDev = Math.Sqrt(variance);
        if (stdDev < 1e-9)
        {
            stdDev = 1e-9;
        }

        var flags = new List<AnomalyFlagDto>();
        for (var i = 0; i < samples.Count; i++)
        {
            var z = Math.Abs((samples[i].Value - mean) / stdDev);
            if (z >= zThreshold)
            {
                flags.Add(new AnomalyFlagDto(i, samples[i].Value, Math.Round(z, 3), samples[i].ObservedUtc));
            }
        }

        return new AnomalyReplayResultDto(
            samples.Count,
            Math.Round(mean, 3),
            Math.Round(stdDev, 3),
            flags);
    }
}