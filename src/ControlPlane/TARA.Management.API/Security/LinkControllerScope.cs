using System.Security.Claims;
using TARA.Contracts.Security;
using TARA.Persistence.Links;

namespace TARA.Management.API.Security;

public static class LinkControllerScope
{
    public static async Task<LinkAccessContext> ResolveAsync(
        HttpContext httpContext,
        LinkTenantStore tenants,
        Guid environmentId,
        CancellationToken cancellationToken)
    {
        var user = httpContext.User;
        var environmentClaim = user.FindFirstValue(TaraClaimTypes.EnvironmentId);
        if (!string.IsNullOrWhiteSpace(environmentClaim) && Guid.TryParse(environmentClaim, out var claimedEnv) && claimedEnv != environmentId)
            throw new LinkForbiddenException("API consumer is not scoped to this environment.");
        var roles = user.FindAll(ClaimTypes.Role)
            .Concat(user.FindAll("role"))
            .Select(c => c.Value)
            .Where(v => !string.IsNullOrWhiteSpace(v))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var permissions = user.FindAll(TaraClaimTypes.Permission)
            .Select(c => c.Value)
            .Where(v => !string.IsNullOrWhiteSpace(v))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (permissions.Count == 0)
            permissions = LinkPermissionCatalog.ExpandRoles(roles).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var isAdmin = roles.Any(r =>
            string.Equals(r, TaraRoles.Admin, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(r, TaraRoles.LinkAdministrator, StringComparison.OrdinalIgnoreCase));

        var actor = user.FindFirstValue(ClaimTypes.Name)
                    ?? user.FindFirstValue(ClaimTypes.NameIdentifier)
                    ?? "unknown";
        var tenantKey = user.FindFirstValue(TaraClaimTypes.TenantExternalKey);

        if (!isAdmin && !string.IsNullOrWhiteSpace(tenantKey))
        {
            var tenantId = await tenants.ResolveTenantIdByExternalKeyAsync(environmentId, tenantKey, cancellationToken)
                           ?? throw new LinkForbiddenException("Unknown tenant scope.");
            return new LinkAccessContext(
                environmentId, actor, false, true, tenantId, permissions, httpContext.TraceIdentifier);
        }

        var defaultScopedRole = roles.Any(r =>
            string.Equals(r, TaraRoles.TenantOperator, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(r, TaraRoles.LinkManager, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(r, TaraRoles.LinkCreator, StringComparison.OrdinalIgnoreCase));
        if (!isAdmin && defaultScopedRole)
        {
            var tenant = await tenants.GetOrCreateDefaultTenantAsync(environmentId, cancellationToken);
            return new LinkAccessContext(
                environmentId, actor, false, true, tenant.Id, permissions, httpContext.TraceIdentifier);
        }

        return new LinkAccessContext(environmentId, actor, isAdmin, false, null, permissions, httpContext.TraceIdentifier);
    }

    public static IReadOnlyList<string> PermissionsFor(ClaimsPrincipal user)
    {
        var permissions = user.FindAll(TaraClaimTypes.Permission)
            .Select(c => c.Value)
            .Where(v => !string.IsNullOrWhiteSpace(v))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (permissions.Count > 0)
            return permissions;

        var roles = user.FindAll(ClaimTypes.Role)
            .Concat(user.FindAll("role"))
            .Select(c => c.Value)
            .Distinct(StringComparer.OrdinalIgnoreCase);
        return LinkPermissionCatalog.ExpandRoles(roles);
    }
}
