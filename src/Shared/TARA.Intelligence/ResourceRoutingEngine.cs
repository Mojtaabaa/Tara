namespace TARA.Intelligence;

public static class ResourceRoutingEngine
{
    public static bool IsMetricFresh(DateTime observedUtc, DateTime nowUtc, TimeSpan staleAfter) =>
        observedUtc > DateTime.MinValue && nowUtc - observedUtc <= staleAfter;

    /// <summary>Lower score is better (CPU + memory pressure).</summary>
    public static double Score(double cpuPercent, double memoryPercent) =>
        Math.Clamp(cpuPercent, 0, 100) + Math.Clamp(memoryPercent, 0, 100);

    public static int PickIndexByScore(IReadOnlyList<double> scores, bool useStaleFallback, IReadOnlyList<bool> freshFlags)
    {
        if (scores.Count == 0)
        {
            return -1;
        }

        if (!useStaleFallback && freshFlags.Count > 0 && freshFlags.All(static f => !f))
        {
            return -1;
        }

        var best = 0;
        var bestScore = double.MaxValue;
        for (var i = 0; i < scores.Count; i++)
        {
            if (!useStaleFallback && freshFlags.Count > i && !freshFlags[i])
            {
                continue;
            }

            if (scores[i] < bestScore)
            {
                bestScore = scores[i];
                best = i;
            }
        }

        return best;
    }
}