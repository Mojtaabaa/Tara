using System.Collections.Concurrent;
using System.Net;
using Yarp.ReverseProxy.Model;

namespace TARA.Gateway;

public sealed class GatewayRateLimitMiddleware(RequestDelegate next, TaraGatewayPolicyProvider policies)
{
    private static readonly ConcurrentDictionary<string, RateCounter> Counters = new(StringComparer.Ordinal);

    public async Task InvokeAsync(HttpContext context)
    {
        var routeId = context.GetReverseProxyFeature()?.Route?.Config.RouteId;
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

        var counter = Counters.GetOrAdd(windowKey, _ => new RateCounter());
        var current = Interlocked.Increment(ref counter.Value);
        if (current > traffic.RequestsPerMinute)
        {
            context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
            context.Response.Headers.RetryAfter = "60";
            await context.Response.WriteAsJsonAsync(new { title = "Rate limit exceeded.", code = "rate_limit" });
            return;
        }

        await next(context);
    }

    private sealed class RateCounter
    {
        public int Value;
    }
}