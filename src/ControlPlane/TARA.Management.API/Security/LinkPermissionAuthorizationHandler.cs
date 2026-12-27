using Microsoft.AspNetCore.Authorization;
using TARA.Contracts.Security;

namespace TARA.Management.API.Security;

public sealed record LinkPermissionRequirement(string Permission) : IAuthorizationRequirement;

public sealed class LinkPermissionAuthorizationHandler : AuthorizationHandler<LinkPermissionRequirement>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        LinkPermissionRequirement requirement)
    {
        if (context.User.Identity?.IsAuthenticated != true)
            return Task.CompletedTask;

        var claims = context.User.FindAll(TaraClaimTypes.Permission)
            .Select(c => c.Value)
            .Where(v => !string.IsNullOrWhiteSpace(v))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (claims.Count == 0)
        {
            var roles = context.User.FindAll(ClaimTypesRole)
                .Concat(context.User.FindAll("role"))
                .Select(c => c.Value)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            claims = LinkPermissionCatalog.ExpandRoles(roles).ToHashSet(StringComparer.OrdinalIgnoreCase);
        }

        if (claims.Contains(requirement.Permission))
            context.Succeed(requirement);

        return Task.CompletedTask;
    }

    private const string ClaimTypesRole = System.Security.Claims.ClaimTypes.Role;
}
