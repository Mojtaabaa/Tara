using System.Security.Claims;
using TARA.Persistence.Gateway;

namespace TARA.Management.API.Security;

public static class GatewayControllerScope
{
    public static async Task<(GatewayTenantScope Scope, Guid? TenantId)> ResolveAsync(
        GatewayAdminService gateway,
        Guid environmentId,
        ClaimsPrincipal user,
        CancellationToken cancellationToken)
    {
        var scope = GatewayTenantScope.FromClaims(user);
        if (scope.IsAdmin || string.IsNullOrWhiteSpace(scope.TenantExternalKey))
        {
            return (scope, null);
        }

        var tenantId = await gateway.ResolveTenantIdByExternalKeyAsync(
            environmentId,
            scope.TenantExternalKey,
            cancellationToken);
        if (tenantId is null)
        {
            throw new UnauthorizedAccessException("Unknown tenant scope.");
        }

        return (scope, tenantId);
    }
}