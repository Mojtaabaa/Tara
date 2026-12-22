using TARA.Contracts.Gateway;

namespace TARA.Gateway;

public sealed class GatewayPolicyDocument
{
    public Dictionary<string, GatewayRoutePolicy> Routes { get; init; } = new(StringComparer.OrdinalIgnoreCase);
    public List<GatewayApiKeyEntry> ApiKeys { get; init; } = [];
    public string ApiKeySalt { get; init; } = string.Empty;
    public GatewayJwtOptions Jwt { get; init; } = new();
    public List<string> RevokedJwtIds { get; init; } = [];
    public List<string> EnabledTenants { get; init; } = [];
}

public sealed class GatewayRoutePolicy
{
    public GatewayRouteSecuritySpec? Security { get; init; }
    public GatewayRouteTrafficSpec? Traffic { get; init; }
    public List<GatewayRouteTrafficSpec>? TrafficRules { get; init; }
}

public sealed class GatewayApiKeyEntry
{
    public required string KeyHash { get; init; }
    public required string Prefix { get; init; }
    public string? TenantExternalKey { get; init; }
}

public sealed class GatewayJwtOptions
{
    public string Issuer { get; init; } = "TARA";
    public string Audience { get; init; } = "TARA.Gateway";
}