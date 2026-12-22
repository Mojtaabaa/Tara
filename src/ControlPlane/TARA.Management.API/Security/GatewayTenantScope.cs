using System.Security.Claims;
using TARA.Contracts.Security;

namespace TARA.Management.API.Security;

public sealed record GatewayTenantScope(bool IsAdmin, string? TenantExternalKey)
{
    public static GatewayTenantScope FromClaims(ClaimsPrincipal user)
    {
        if (user.IsInRole(TaraRoles.Admin))
        {
            return new GatewayTenantScope(true, null);
        }

        var tenant = user.FindFirstValue(TaraClaimTypes.TenantExternalKey)?.Trim();
        return new GatewayTenantScope(false, string.IsNullOrEmpty(tenant) ? null : tenant);
    }

    public void EnsureTenantAccess(string? resourceTenantExternalKey)
    {
        if (IsAdmin || string.IsNullOrWhiteSpace(resourceTenantExternalKey))
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(TenantExternalKey) ||
            !string.Equals(TenantExternalKey, resourceTenantExternalKey, StringComparison.OrdinalIgnoreCase))
        {
            throw new UnauthorizedAccessException("Tenant scope violation.");
        }
    }
}