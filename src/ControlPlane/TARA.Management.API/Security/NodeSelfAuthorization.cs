using Microsoft.AspNetCore.Authorization;
using TARA.Contracts.Security;

namespace TARA.Management.API.Security;

public sealed class NodeSelfRequirement : IAuthorizationRequirement;

public sealed class NodeSelfAuthorizationHandler(IHttpContextAccessor httpContextAccessor)
    : AuthorizationHandler<NodeSelfRequirement>
{
    protected override Task HandleRequirementAsync(
        AuthorizationHandlerContext context,
        NodeSelfRequirement requirement)
    {
        if (!context.User.IsInRole(TaraRoles.Node))
        {
            return Task.CompletedTask;
        }

        var http = httpContextAccessor.HttpContext;
        if (http is null ||
            !http.Request.RouteValues.TryGetValue("nodeId", out var routeNodeId) ||
            routeNodeId is null)
        {
            return Task.CompletedTask;
        }

        var claimNodeId = context.User.FindFirst(TaraClaimTypes.NodeId)?.Value;
        if (claimNodeId is not null &&
            Guid.TryParse(claimNodeId, out var parsedClaim) &&
            Guid.TryParse(routeNodeId.ToString(), out var parsedRoute) &&
            parsedClaim == parsedRoute)
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}