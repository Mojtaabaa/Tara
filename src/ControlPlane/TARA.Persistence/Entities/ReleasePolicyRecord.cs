namespace TARA.Persistence.Entities;

public sealed class ReleasePolicyRecord
{
    public Guid Id { get; set; }
    public Guid EnvironmentId { get; set; }
    public required string RouteId { get; set; }
    public required string CanaryClusterId { get; set; }
    public int CanaryWeightPercent { get; set; }
    public EnvironmentRecord Environment { get; set; } = null!;
}