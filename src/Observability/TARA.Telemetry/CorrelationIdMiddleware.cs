using System.Diagnostics;
using Microsoft.AspNetCore.Http;
using TARA.Contracts.Telemetry;

namespace TARA.Telemetry;

public sealed class CorrelationIdMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var correlationId = context.Request.Headers[TaraTelemetryHeaders.CorrelationId].FirstOrDefault();
        if (string.IsNullOrWhiteSpace(correlationId))
        {
            correlationId = Activity.Current?.TraceId.ToString();
            if (string.IsNullOrWhiteSpace(correlationId))
            {
                correlationId = Guid.NewGuid().ToString("N");
            }
        }

        context.TraceIdentifier = correlationId;
        context.Response.OnStarting(() =>
        {
            context.Response.Headers[TaraTelemetryHeaders.CorrelationId] = correlationId;
            return Task.CompletedTask;
        });

        Activity.Current?.SetTag("tara.correlation_id", correlationId);

        await next(context);
    }
}