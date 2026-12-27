using System.Security.Claims;
using TARA.Contracts.Security;

namespace TARA.Management.API.Security;

public static class OidcRoleMapper
{
    public static string MapRole(ClaimsPrincipal principal, TaraOidcOptions options)
    {
        var adminRoles = options.AdminRoles
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var roleClaims = principal.FindAll(options.RoleClaimType)
            .Concat(principal.FindAll(ClaimTypes.Role))
            .Select(c => c.Value)
            .Where(v => !string.IsNullOrWhiteSpace(v));

        foreach (var role in roleClaims)
        {
            if (adminRoles.Contains(role))
            {
                return TaraRoles.Admin;
            }

            if (string.Equals(role, TaraRoles.Admin, StringComparison.OrdinalIgnoreCase))
                return TaraRoles.Admin;
            if (string.Equals(role, TaraRoles.Viewer, StringComparison.OrdinalIgnoreCase))
                return TaraRoles.Viewer;
            if (string.Equals(role, TaraRoles.TenantOperator, StringComparison.OrdinalIgnoreCase))
                return TaraRoles.TenantOperator;
            if (string.Equals(role, TaraRoles.LinkAdministrator, StringComparison.OrdinalIgnoreCase))
                return TaraRoles.LinkAdministrator;
            if (string.Equals(role, TaraRoles.LinkManager, StringComparison.OrdinalIgnoreCase))
                return TaraRoles.LinkManager;
            if (string.Equals(role, TaraRoles.LinkCreator, StringComparison.OrdinalIgnoreCase))
                return TaraRoles.LinkCreator;
            if (string.Equals(role, TaraRoles.LinkAnalyst, StringComparison.OrdinalIgnoreCase))
                return TaraRoles.LinkAnalyst;
            if (string.Equals(role, TaraRoles.LinkViewer, StringComparison.OrdinalIgnoreCase))
                return TaraRoles.LinkViewer;
        }

        return options.DefaultRole;
    }

    public static string ResolveDisplayName(ClaimsPrincipal principal)
    {
        return principal.FindFirstValue("name")
            ?? principal.FindFirstValue(ClaimTypes.Name)
            ?? principal.FindFirstValue(ClaimTypes.Email)
            ?? principal.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? "User";
    }

    public static string ResolveSubject(ClaimsPrincipal principal)
    {
        return principal.FindFirstValue(ClaimTypes.Email)
            ?? principal.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? principal.FindFirstValue(ClaimTypes.Name)
            ?? "oidc-user";
    }
}