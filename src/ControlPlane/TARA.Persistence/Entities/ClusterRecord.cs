namespace TARA.Persistence.Entities;

public sealed class ClusterRecord
{
    public Guid Id { get; set; }
    public Guid EnvironmentId { get; set; }
    public required string ClusterId { get; set; }
    public required string LoadBalancingPolicy { get; set; }

    public bool SessionAffinityEnabled { get; set; }
    public EnvironmentRecord Environment { get; set; } = null!;
    public ICollection<DestinationRecord> Destinations { get; set; } = [];
}