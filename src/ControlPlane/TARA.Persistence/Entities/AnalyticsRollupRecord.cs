namespace TARA.Persistence.Entities;

public sealed class AnalyticsRollupRecord
{
    public Guid Id { get; set; }
    public Guid EnvironmentId { get; set; }
    public DateTime BucketStartUtc { get; set; }
    public long RequestCount { get; set; }
    public long ServerErrorCount { get; set; }
    public double AvailabilityPercent { get; set; }
    public double LatencyP50Ms { get; set; }
    public double LatencyP95Ms { get; set; }
    public double LatencyP99Ms { get; set; }
    public EnvironmentRecord Environment { get; set; } = null!;
}