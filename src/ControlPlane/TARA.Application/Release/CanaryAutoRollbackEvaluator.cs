using TARA.Contracts.Release;

namespace TARA.Application.Release;

public static class CanaryAutoRollbackEvaluator
{
    public static bool ShouldRollback(
        CanaryAnalyticsDto canary,
        long minCanaryRequests,
        double maxCanaryErrorPercent)
    {
        if (canary.RequestCount < minCanaryRequests)
        {
            return false;
        }

        return canary.ErrorPercent >= maxCanaryErrorPercent;
    }
}