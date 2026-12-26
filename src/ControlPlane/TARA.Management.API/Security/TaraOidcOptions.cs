using TARA.Contracts.Security;

namespace TARA.Management.API.Security;

public sealed class TaraOidcOptions
{
    public const string SectionName = "Tara:Oidc";
    public const string HandoffScheme = "OidcHandoff";

    public bool Enabled { get; init; }
    public string? Authority { get; init; }
    public string? ClientId { get; init; }
    public string? ClientSecret { get; init; }
    public string ProviderLabel { get; init; } = "Organization SSO";
    public string RoleClaimType { get; init; } = "role";
    public string DefaultRole { get; init; } = TaraRoles.Viewer;
    public string AdminRoles { get; init; } = "Admin,tara-admin";
    public string CallbackPath { get; init; } = "/api/v1/auth/oidc/callback";
}