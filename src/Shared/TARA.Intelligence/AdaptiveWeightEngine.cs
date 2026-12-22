namespace TARA.Intelligence;

public static class AdaptiveWeightEngine
{
    public static int ComputeEffectiveWeight(
        int baselineWeight,
        double destinationLatencyMs,
        double clusterMedianLatencyMs,
        int minWeight,
        int maxWeight,
        bool killSwitchActive,
        int? manualOverrideWeight)
    {
        minWeight = Math.Clamp(minWeight, 1, 100);
        maxWeight = Math.Clamp(maxWeight, minWeight, 100);
        baselineWeight = Math.Clamp(baselineWeight, minWeight, maxWeight);

        if (manualOverrideWeight is int manual)
        {
            return Math.Clamp(manual, minWeight, maxWeight);
        }

        if (killSwitchActive)
        {
            return baselineWeight;
        }

        if (clusterMedianLatencyMs <= 0 || destinationLatencyMs <= 0)
        {
            return baselineWeight;
        }

        var ratio = clusterMedianLatencyMs / destinationLatencyMs;
        ratio = Math.Clamp(ratio, 0.5, 2.0);
        var adjusted = (int)Math.Round(baselineWeight * ratio, MidpointRounding.AwayFromZero);
        return Math.Clamp(adjusted, minWeight, maxWeight);
    }
}