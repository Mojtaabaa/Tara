using System.Net;
using TARA.Gateway;
using Yarp.ReverseProxy.Model;

namespace TARA.Gateway;

public sealed class GatewayRateLimitMiddleware(
    RequestDelegate next,
    TaraGatewayPolicyProvider policies,
    IGatewayRateLimiter limiter)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var routeId = context.GetReverseProxyFeature()?.Route?.Config.RouteId
            ?? GatewayAuthenticationMiddleware.InferRouteIdFromPath(context.Request.Path);
        var policy = policies.ResolveRoutePolicy(routeId);
        var traffic = policy?.Traffic;
        if (traffic is null || traffic.RequestsPerMinute <= 0)
        {
            await next(context);
            return;
        }

        var tenant = context.Items[GatewayAuthenticationMiddleware.TenantItemKey] as string ?? "-";
        var clientIp = (context.Connection.RemoteIpAddress ?? IPAddress.Loopback).ToString();
        var windowKey = $"{routeId ?? "*"}|{tenant}|{clientIp}|{DateTime.UtcNow:yyyyMMddHHmm}";

        var result = await limiter.TryAcquireAsync(windowKey, traffic.RequestsPerMinute, context.RequestAborted);
        if (!result.Allowed)
        {
            context.Response.StatusCode = result.RedisUnavailable
                ? StatusCodes.Status503ServiceUnavailable
                : StatusCodes.Status429TooManyRequests;
            context.Response.Headers.RetryAfter = "60";
            var code = result.RedisUnavailable ? "rate_limit_backend_unavailable" : "rate_limit";
            await context.Response.WriteAsJsonAsync(new { title = "Rate limit exceeded.", code });
            return;
        }

        await next(context);
    }
}