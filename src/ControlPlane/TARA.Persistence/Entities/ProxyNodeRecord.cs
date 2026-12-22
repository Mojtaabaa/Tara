using TARA.Contracts.Nodes;

namespace TARA.Persistence.Entities;

public sealed class ProxyNodeRecord
{
    public Guid Id { get; set; }

    public Guid EnvironmentId { get; set; }

    public required string Name { get; set; }

    public bool Enabled { get; set; } = true;

    public int ReportedAppliedVersion { get; set; }

    public string ReportedState { get; set; } = NodePresenceStates.Unknown;

    public DateTime? LastSeenUtc { get; set; }

    /// <summary>Normalized SHA-1 thumbprint (40 hex) for mTLS client certificate binding.</summary>
    public string? ClientCertificateThumbprint { get; set; }

    public EnvironmentRecord Environment { get; set; } = null!;

    public ICollection<NodeConfigurationStateRecord> ConfigurationStates { get; set; } = [];
}