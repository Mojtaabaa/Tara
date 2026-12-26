namespace TARA.Contracts.Routing;

public sealed record RouteDto(
    string Id,
    string ClusterId,
    string MatchPath,
    IReadOnlyList<string> MatchHosts,
    int Order,
    string? PathRemovePrefix);

public sealed record CreateRouteRequest(
    string Id,
    string ClusterId,
    string MatchPath,
    IReadOnlyList<string>? MatchHosts,
    int Order = 0,
    string? PathRemovePrefix = null);

public sealed record UpdateRouteRequest(
    string ClusterId,
    string MatchPath,
    IReadOnlyList<string>? MatchHosts,
    int Order = 0,
    string? PathRemovePrefix = null);