namespace TARA.Contracts.Routing;

public sealed record DestinationDto(
    string Id,
    string Address,
    int Weight,
    bool Enabled,
    bool Draining = false);

public sealed record HealthPolicyDto(
    string Path = "/health/ready",
    int IntervalSec = 10,
    int TimeoutSec = 5,
    int FailureCount = 3,
    int RecoveryCount = 2,
    int GraceSec = 0);

public sealed record ClusterDto(
    string Id,
    string Policy,
    HealthPolicyDto Health,
    IReadOnlyList<DestinationDto> Destinations,
    bool SessionAffinityEnabled = false);

public sealed record CreateClusterRequest(
    string Id,
    string Policy,
    IReadOnlyList<DestinationDto> Destinations,
    bool SessionAffinityEnabled = false);

public sealed record UpdateClusterRequest(
    string Policy,
    IReadOnlyList<DestinationDto> Destinations,
    bool SessionAffinityEnabled = false);