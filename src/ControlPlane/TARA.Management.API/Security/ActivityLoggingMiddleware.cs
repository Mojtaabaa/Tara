using System.Security.Claims;
using System.Text;
using TARA.Application.Abstractions;

namespace TARA.Management.API.Security;

public sealed class ActivityLoggingMiddleware(RequestDelegate next)
{
    private static readonly HashSet<string> WriteMethods = new(StringComparer.OrdinalIgnoreCase)
    {
        HttpMethods.Post,
        HttpMethods.Put,
        HttpMethods.Patch,
        HttpMethods.Delete,
    };

    private const int BodyCaptureLimit = 6000;

    public async Task InvokeAsync(HttpContext context, IActivityLogWriter activityWriter)
    {
        string? requestBody = null;
        if (WriteMethods.Contains(context.Request.Method) && context.Request.ContentLength > 0)
        {
            context.Request.EnableBuffering();
            using var reader = new StreamReader(context.Request.Body, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, leaveOpen: true);
            var raw = await reader.ReadToEndAsync(context.RequestAborted);
            context.Request.Body.Position = 0;
            requestBody = raw.Length > BodyCaptureLimit ? raw[..BodyCaptureLimit] : raw;
        }

        await next(context);

        if (!WriteMethods.Contains(context.Request.Method))
            return;

        if (context.Request.Path.StartsWithSegments("/api/v1/auth", StringComparison.OrdinalIgnoreCase))
            return;

        var user = context.User;
        if (user.Identity?.IsAuthenticated != true)
            return;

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

        var action = $"{context.Request.Method} {context.Request.Path}";
        var resourceId = context.Request.RouteValues.TryGetValue("environmentId", out var envId)
            ? envId?.ToString()
            : context.Request.RouteValues.Values.FirstOrDefault()?.ToString();

        await activityWriter.AppendAsync(
            actor,
            action,
            resourceType: null,
            resourceId: resourceId?.ToString(),
            beforeJson: null,
            afterJson: requestBody,
            detail: outcome == "Success" ? "Request accepted" : $"HTTP {context.Response.StatusCode}",
            outcome,
            context.TraceIdentifier,
            context.RequestAborted);
    }
}