using System.Security.Claims;
using System.Text;
using TARA.Application.Abstractions;
using TARA.Common.Security;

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

    private const int BodyCaptureLimit = 256_000;

    public async Task InvokeAsync(HttpContext context, IActivityLogWriter activityWriter)
    {
        string? redactedRequestBody = null;
        if (WriteMethods.Contains(context.Request.Method) && context.Request.ContentLength > 0)
        {
            var contentType = context.Request.ContentType;
            if (!string.IsNullOrWhiteSpace(contentType) &&
                contentType.Contains("json", StringComparison.OrdinalIgnoreCase))
            {
                if (context.Request.ContentLength > BodyCaptureLimit)
                {
                    redactedRequestBody = SensitiveDataRedactor.BodyTooLarge;
                }
                else
                {
                    context.Request.EnableBuffering();
                    try
                    {
                        using var reader = new StreamReader(context.Request.Body, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, leaveOpen: true);
                        var raw = await reader.ReadToEndAsync(context.RequestAborted);
                        redactedRequestBody = SensitiveDataRedactor.RedactBody(raw, contentType);
                    }
                    catch
                    {
                        redactedRequestBody = SensitiveDataRedactor.InvalidJsonBody;
                    }
                    finally
                    {
                        if (context.Request.Body.CanSeek)
                            context.Request.Body.Position = 0;
                    }
                }
            }
            else
            {
                redactedRequestBody = SensitiveDataRedactor.NonJsonBody;
            }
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

        var action = $"{context.Request.Method} {SensitiveDataRedactor.RedactUrl(context.Request.Path.Value)}";
        var resourceId = context.Request.RouteValues.TryGetValue("environmentId", out var envId)
            ? envId?.ToString()
            : context.Request.RouteValues.Values.FirstOrDefault()?.ToString();

        await activityWriter.AppendAsync(
            actor,
            action,
            resourceType: null,
            resourceId: resourceId?.ToString(),
            beforeJson: null,
            afterJson: redactedRequestBody,
            detail: outcome == "Success" ? "Request accepted" : $"HTTP {context.Response.StatusCode}",
            outcome,
            context.TraceIdentifier,
            context.RequestAborted);
    }
}
