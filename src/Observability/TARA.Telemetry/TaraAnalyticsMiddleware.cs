using System.Diagnostics;
using Microsoft.AspNetCore.Http;

namespace TARA.Telemetry;

public sealed class TaraAnalyticsMiddleware(RequestDelegate next, TaraAnalyticsCollector collector)
{
    public async Task InvokeAsync(HttpContext context)
    {
        if (context.Request.Path.StartsWithSegments("/metrics", StringComparison.OrdinalIgnoreCase) ||
            context.Request.Path.StartsWithSegments("/health", StringComparison.OrdinalIgnoreCase))
        {
            await next(context);
            return;
        }

        var sw = Stopwatch.StartNew();
        await next(context);
        sw.Stop();
        var tenant = context.Items["Tara.Gateway.Tenant"] as string;
        var destinationId = context.Items["Tara.Ewma.DestinationId"] as string;
        var isCanary = destinationId is not null &&
                       destinationId.StartsWith("canary-", StringComparison.OrdinalIgnoreCase);
        collector.Record(context.Response.StatusCode, sw.Elapsed.TotalMilliseconds, tenant, isCanary);
    }
}