namespace TARA.Persistence.Entities;

public sealed class PublishApprovalRecord
{
    public Guid Id { get; set; }
    public Guid EnvironmentId { get; set; }
    public required string RequestedBy { get; set; }
    public DateTime CreatedUtc { get; set; }
    public DateTime? ConsumedUtc { get; set; }
    public EnvironmentRecord Environment { get; set; } = null!;
}