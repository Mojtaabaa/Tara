using System.Security.Claims;
using TARA.Application.Abstractions;
using TARA.Common.Security;

namespace TARA.Management.API.Security;

public sealed class AuditLoggingMiddleware(RequestDelegate next)
{
    private static readonly HashSet<string> WriteMethods = new(StringComparer.OrdinalIgnoreCase)
    {
        HttpMethods.Post,
        HttpMethods.Put,
        HttpMethods.Patch,
        HttpMethods.Delete,
    };

    public async Task InvokeAsync(HttpContext context, IAuditWriter auditWriter)
    {
        await next(context);

        if (!WriteMethods.Contains(context.Request.Method))
        {
            return;
        }

        if (context.Request.Path.StartsWithSegments("/api/v1/auth", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var user = context.User;
        if (user.Identity?.IsAuthenticated != true)
        {
            return;
        }

        var actor = user.FindFirstValue(ClaimTypes.Name)
            ?? user.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? "unknown";

        var outcome = context.Response.StatusCode switch
        {
            >= 200 and < 300 => "Success",
            StatusCodes.Status403Forbidden => "Forbidden",
            StatusCodes.Status401Unauthorized => "Unauthorized",
            _ => "Failed",
        };

        var action = $"{context.Request.Method} {SensitiveDataRedactor.RedactUrl(context.Request.Path.Value)}";
        await auditWriter.AppendAsync(
            actor,
            action,
            context.Request.RouteValues.TryGetValue("environmentId", out var envId) ? envId?.ToString() : null,
            outcome,
            context.TraceIdentifier,
            context.RequestAborted);
    }
}