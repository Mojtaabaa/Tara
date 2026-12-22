namespace TARA.Contracts.Nodes;

public sealed record ProxyNodeDto(
    Guid Id,
    string Name,
    int AppliedVersion,
    DateTime? LastSeenUtc,
    string State);

public sealed record RegisterProxyNodeRequest(string Name);

/// <summary>40-hex SHA-1 thumbprint, or null/empty to clear binding.</summary>
public sealed record UpdateProxyNodeClientCertificateRequest(string? Thumbprint);

public sealed record DestinationProbeReportDto(
    string ClusterId,
    string DestinationId,
    string Status);

public interface INodeDestinationProbeProvider
{
    IReadOnlyList<DestinationProbeReportDto> GetDestinationReports();
}

public interface INodeRuntimePresenceProvider
{
    string GetReportedPresenceState();
}

public sealed record NodeHeartbeatRequest(
    int AppliedVersion,
    string State,
    IReadOnlyList<DestinationProbeReportDto>? Destinations = null);

public sealed record NodeSnapshotDto(
    int Version,
    string Sha256,
    string ConfigJson);

public sealed record NodeAckRequest(
    string State,
    string? ErrorCode = null);

public static class NodePresenceStates
{
    public const string Online = "Online";
    public const string Offline = "Offline";
    public const string Degraded = "Degraded";
    public const string Unknown = "Unknown";
}

public static class NodeAckStates
{
    public const string Applied = "Applied";
    public const string Failed = "Failed";
    public const string Superseded = "Superseded";
    public const string Pending = "Pending";
}