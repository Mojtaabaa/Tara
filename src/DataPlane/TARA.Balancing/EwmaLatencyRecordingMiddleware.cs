using System.Diagnostics;
using Microsoft.AspNetCore.Http;

namespace TARA.Balancing;

public sealed class EwmaLatencyRecordingMiddleware(RequestDelegate next, EwmaLatencyStore latency)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var sw = Stopwatch.StartNew();
        try
        {
            await next(context);
        }
        finally
        {
            sw.Stop();
            if (context.Items.TryGetValue("Tara.Ewma.DestinationId", out var idObj) &&
                idObj is string destinationId &&
                context.Response.StatusCode < 500)
            {
                latency.Record(destinationId, sw.Elapsed.TotalMilliseconds);
            }
        }
    }
}