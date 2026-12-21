namespace TARA.Persistence.Entities;

public sealed class NodeDestinationHealthRecord
{
    public Guid NodeId { get; set; }
    public required string ClusterId { get; set; }
    public required string DestinationId { get; set; }
    public required string Status { get; set; }
    public DateTime ObservedUtc { get; set; }

    public ProxyNodeRecord Node { get; set; } = null!;
}