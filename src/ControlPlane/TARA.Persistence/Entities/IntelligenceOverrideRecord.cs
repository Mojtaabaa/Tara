namespace TARA.Persistence.Entities;

public sealed class IntelligenceOverrideRecord
{
    public Guid Id { get; set; }
    public Guid EnvironmentId { get; set; }
    public required string ClusterId { get; set; }
    public required string DestinationId { get; set; }
    public int Weight { get; set; }
    public DateTime CreatedUtc { get; set; }
    public DateTime? ExpiresUtc { get; set; }
}