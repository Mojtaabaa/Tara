namespace TARA.Contracts.Gateway;

public sealed record TenantDto(Guid Id, string ExternalKey, bool Enabled);

public sealed record CreateTenantRequest(string ExternalKey);

public sealed record UpdateTenantRequest(bool Enabled);

public sealed record GatewaySecurityPolicyDto(
    Guid Id,
    string? RouteId,
    GatewayRouteSecuritySpec Security);

public sealed record UpsertGatewaySecurityPolicyRequest(
    string? RouteId,
    GatewayRouteSecuritySpec Security);

public sealed record GatewayTrafficPolicyDto(
    Guid Id,
    string? RouteId,
    Guid? TenantId,
    GatewayRouteTrafficSpec Traffic);

public sealed record UpsertGatewayTrafficPolicyRequest(
    string? RouteId,
    Guid? TenantId,
    GatewayRouteTrafficSpec Traffic);

public sealed record GatewayApiKeyCreatedDto(Guid Id, string Key, string Prefix, Guid? TenantId);

public sealed record GatewayApiKeyDto(Guid Id, string Prefix, Guid? TenantId, DateTime? RevokedUtc);

public sealed record CreateGatewayApiKeyRequest(Guid? TenantId, string? Label);

public sealed record GatewayJwtRevocationDto(Guid Id, string JwtId, string? TenantExternalKey, DateTime RevokedUtc);

public sealed record RevokeGatewayJwtRequest(string JwtId, string? TenantExternalKey);

public sealed record GatewayDevTokenResponse(string AccessToken, int ExpiresInSeconds, string JwtId, string TenantExternalKey);

public sealed class GatewayRouteSecuritySpec
{
    public bool RequireAuthentication { get; set; }
    public bool AllowApiKey { get; set; } = true;
    public bool AllowJwt { get; set; } = true;
    public string[] AllowedIpCidrs { get; set; } = [];
    public string[] DeniedIpCidrs { get; set; } = [];
}

public sealed class GatewayRouteTrafficSpec
{
    public string? TenantExternalKey { get; set; }
    public int RequestsPerMinute { get; set; }
    public int MaxConcurrent { get; set; }
    public int MaxQueueDepth { get; set; }
}