using System.Net;
using System.Security.Claims;
using System.IdentityModel.Tokens.Jwt;
using Yarp.ReverseProxy.Model;

namespace TARA.Gateway;

public sealed class GatewayConcurrencyMiddleware(
    RequestDelegate next,
    TaraGatewayPolicyProvider policies,
    IGatewayConcurrencyLimiter limiter)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var routeId = context.GetReverseProxyFeature()?.Route?.Config.RouteId
            ?? GatewayAuthenticationMiddleware.InferRouteIdFromPath(context.Request.Path);
        var policy = policies.ResolveRoutePolicy(routeId);
        var tenant = context.Items[GatewayAuthenticationMiddleware.TenantItemKey] as string;
        var traffic = GatewayTrafficResolver.Resolve(policy, tenant);
        if (traffic is null || traffic.MaxConcurrent <= 0)
        {
            await next(context);
            return;
        }

        var user = context.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value
            ?? context.User?.FindFirst(JwtRegisteredClaimNames.Sub)?.Value
            ?? "-";
        var clientIp = (context.Connection.RemoteIpAddress ?? IPAddress.Loopback).ToString();
        var key = $"{routeId ?? "*"}|{tenant ?? "-"}|{user}|{clientIp}";

        var acquired = await limiter.TryAcquireAsync(
            key,
            traffic.MaxConcurrent,
            traffic.MaxQueueDepth,
            context.RequestAborted);
        if (!acquired.Allowed)
        {
            context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            context.Response.Headers.RetryAfter = "5";
            await context.Response.WriteAsJsonAsync(new { title = "Gateway concurrency queue full.", code = "concurrency_shed" });
            return;
        }

        try
        {
            await next(context);
        }
        finally
        {
            acquired.Release?.Dispose();
        }
    }
}