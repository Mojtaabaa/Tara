using System.Text.Json;
using System.Text.RegularExpressions;
using TARA.Persistence.Links;

namespace TARA.Management.API.Links;

public sealed partial class LinkApiConsumerAuthenticationMiddleware(
    RequestDelegate next,
    IConfiguration configuration,
    ILogger<LinkApiConsumerAuthenticationMiddleware> logger)
{
    public const string ApiKeyHeader = "X-Tara-Api-Key";

    [GeneratedRegex("^/api/v1/environments/(?<env>[0-9a-fA-F-]{36})(?:/|$)", RegexOptions.Compiled)]
    private static partial Regex EnvironmentRouteRegex();

    public async Task InvokeAsync(HttpContext context, LinkApiConsumerService consumers)
    {
        if (!context.Request.Headers.TryGetValue(ApiKeyHeader, out var keyValues) ||
            string.IsNullOrWhiteSpace(keyValues.FirstOrDefault()))
        {
            await next(context);
            return;
        }
        if (context.User.Identity?.IsAuthenticated == true)
        {
            // Explicit bearer token takes precedence; do not silently mix credentials.
            await next(context);
            return;
        }

        if (!configuration.GetValue("Tara:Link:Enabled", false) ||
            !configuration.GetValue("Tara:Link:Enterprise:Enabled", false) ||
            !configuration.GetValue("Tara:Link:Enterprise:ApiConsumersEnabled", false))
        {
            await WriteProblemAsync(context, StatusCodes.Status404NotFound, "link_feature_disabled", "API consumer access is disabled.");
            return;
        }

        var match = EnvironmentRouteRegex().Match(context.Request.Path.Value ?? string.Empty);
        if (!match.Success || !Guid.TryParse(match.Groups["env"].Value, out var environmentId))
        {
            await WriteProblemAsync(context, StatusCodes.Status400BadRequest, "environment_required", "API consumer requests must target an environment route.");
            return;
        }

        try
        {
            var remoteIp = context.Connection.RemoteIpAddress?.ToString();
            var result = await consumers.AuthenticateAsync(keyValues.FirstOrDefault(), environmentId, remoteIp, context.RequestAborted);
            if (!result.Authenticated || result.Principal is null)
            {
                if (result.StatusCode == StatusCodes.Status429TooManyRequests)
                    context.Response.Headers.RetryAfter = "60";
                await WriteProblemAsync(context, result.StatusCode, result.Code ?? "invalid_api_key", result.Message ?? "API key authentication failed.");
                return;
            }
            context.User = result.Principal;
            context.Response.Headers["X-Tara-Api-Consumer"] = result.Consumer?.Id.ToString("D") ?? string.Empty;
            await next(context);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "API consumer authentication failed.");
            await WriteProblemAsync(context, StatusCodes.Status401Unauthorized, "invalid_api_key", "API key authentication failed.");
        }
    }

    private static async Task WriteProblemAsync(HttpContext context, int status, string code, string detail)
    {
        context.Response.StatusCode = status;
        context.Response.ContentType = "application/problem+json; charset=utf-8";
        var payload = new
        {
            title = status == StatusCodes.Status429TooManyRequests ? "Quota exceeded" : "Authentication failed",
            status,
            detail,
            code,
            traceId = context.TraceIdentifier,
            instance = context.Request.Path.Value,
        };
        await context.Response.WriteAsync(JsonSerializer.Serialize(payload, new JsonSerializerOptions(JsonSerializerDefaults.Web)));
    }
}
