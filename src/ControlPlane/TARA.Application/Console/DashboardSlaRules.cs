namespace TARA.Application.Console;

public sealed class OperatorDashboardSnapshot
{
    public Guid EnvironmentId { get; init; }
    public int NodeCount { get; init; }
    public int NodesOnline { get; init; }
    public int DestinationsHealthy { get; init; }
    public int DestinationsTotal { get; init; }
    public bool RuntimeStale { get; init; }
    public bool InMaintenance { get; init; }
    public double? AvailabilityPercent { get; init; }
    public double? LatencyP95Ms { get; init; }
    public bool AnalyticsUnavailable { get; init; }
}

public static class DashboardSlaRules
{
    public static DashboardSlaThresholds ResolveThresholds(
        ConsoleSiteSettings settings,
        Guid environmentId)
    {
        var id = environmentId.ToString("D");
        if (settings.EnvironmentDashboardSla.TryGetValue(id, out var envSla))
        {
            return envSla;
        }

        return settings.DashboardSla;
    }

    public static bool IsSlaWebhookTrigger(OperatorDashboardSnapshot snapshot, DashboardSlaThresholds thresholds)
    {
        if (!snapshot.AnalyticsUnavailable && snapshot.AvailabilityPercent is not null
            && snapshot.AvailabilityPercent < thresholds.AvailabilityCritPercent)
        {
            return true;
        }

        if (!snapshot.AnalyticsUnavailable && snapshot.LatencyP95Ms is not null
            && snapshot.LatencyP95Ms > thresholds.LatencyP95CritMs)
        {
            return true;
        }

        return false;
    }
}