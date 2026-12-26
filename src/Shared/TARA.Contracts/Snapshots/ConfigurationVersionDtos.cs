namespace TARA.Contracts.Snapshots;

public sealed record ConfigurationVersionListItemDto(
    int Version,
    string Status,
    DateTime CreatedUtc,
    string Sha256,
    bool IsActive);

public sealed record ConfigurationVersionDetailDto(
    int Version,
    string Sha256,
    DateTime CreatedUtc);

public sealed record ConfigurationVersionSummaryDto(
    int Version,
    string Sha256,
    IReadOnlyList<string> RouteIds,
    IReadOnlyList<string> ClusterIds,
    IReadOnlyDictionary<string, int> DestinationCountsByCluster);

public sealed record ClusterDestinationCountChangeDto(
    string ClusterId,
    int LeftDestinationCount,
    int RightDestinationCount);

public sealed record ConfigurationVersionCompareDto(
    int LeftVersion,
    int RightVersion,
    bool IdenticalSha256,
    IReadOnlyList<string> RoutesAdded,
    IReadOnlyList<string> RoutesRemoved,
    IReadOnlyList<string> ClustersAdded,
    IReadOnlyList<string> ClustersRemoved,
    IReadOnlyList<ClusterDestinationCountChangeDto> DestinationCountChanges);