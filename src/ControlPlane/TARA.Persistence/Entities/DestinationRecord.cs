namespace TARA.Persistence.Entities;

public sealed class DestinationRecord
{
    public Guid Id { get; set; }
    public Guid ClusterRecordId { get; set; }
    public required string DestinationId { get; set; }
    public required string Address { get; set; }
    public int Weight { get; set; } = 100;
    public bool Enabled { get; set; } = true;

    public bool Draining { get; set; }
    public ClusterRecord Cluster { get; set; } = null!;
}