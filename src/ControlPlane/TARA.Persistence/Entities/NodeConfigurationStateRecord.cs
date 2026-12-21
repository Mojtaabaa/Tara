namespace TARA.Persistence.Entities;

public sealed class NodeConfigurationStateRecord
{
    public Guid NodeId { get; set; }

    public int VersionNumber { get; set; }

    public required string State { get; set; }

    public DateTime? AppliedUtc { get; set; }

    public string? ErrorCode { get; set; }

    public ProxyNodeRecord Node { get; set; } = null!;
}