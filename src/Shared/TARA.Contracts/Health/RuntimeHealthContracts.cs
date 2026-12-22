namespace TARA.Contracts.Health;

public static class RuntimeHealthStatuses
{
    public const string Healthy = "Healthy";
    public const string Degraded = "Degraded";
    public const string Unhealthy = "Unhealthy";
    public const string Unknown = "Unknown";
}

public static class DestinationRuntimeStatuses
{
    public const string Healthy = "Healthy";
    public const string Unhealthy = "Unhealthy";
    public const string Unknown = "Unknown";
    public const string Disabled = "Disabled";
    public const string Draining = "Draining";
    /// <summary>Application circuit breaker is open; destination is excluded from load balancing.</summary>
    public const string CircuitOpen = "CircuitOpen";
    /// <summary>Outlier detection ejected destination from load balancing (error rate / latency).</summary>
    public const string OutlierEjected = "OutlierEjected";
}

public sealed record DestinationHealthItemDto(
    string ClusterId,
    string DestinationId,
    string Status);

public sealed record EnvironmentHealthSummaryDto(
    string Status,
    bool Stale,
    DateTime ObservedUtc,
    IReadOnlyList<DestinationHealthItemDto> Destinations);