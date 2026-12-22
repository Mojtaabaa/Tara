using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace TARA.Runtime.Configuration;

/// <summary>P4-02 — fire-and-forget mirror to shadow base URI; response never returned to client.</summary>
public sealed class TaraShadowMirroringMiddleware(
    RequestDelegate next,
    IConfiguration configuration,
    IHttpClientFactory httpClientFactory,
    ILogger<TaraShadowMirroringMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var rules = configuration.GetSection("Tara:Mirroring:Routes").GetChildren().ToList();
        var path = context.Request.Path.Value ?? string.Empty;

        await next(context);

        foreach (var rule in rules)
        {
            var prefix = rule["PathPrefix"];
            var shadowBase = rule["ShadowBaseUri"];
            if (string.IsNullOrWhiteSpace(prefix) || string.IsNullOrWhiteSpace(shadowBase))
            {
                continue;
            }

            if (!path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var allowedMethods = rule.GetSection("AllowedMethods").Get<string[]>() ?? ["GET", "HEAD"];
            if (!allowedMethods.Contains(context.Request.Method, StringComparer.OrdinalIgnoreCase))
            {
                return;
            }

            if (context.Request.Headers.ContainsKey("Authorization"))
            {
                return;
            }

            _ = MirrorAsync(shadowBase, path, context.Request.QueryString.Value);
            return;
        }
    }

    private async Task MirrorAsync(string shadowBase, string path, string? query)
    {
        try
        {
            var client = httpClientFactory.CreateClient("TaraShadowMirror");
            var uri = new Uri(new Uri(shadowBase.TrimEnd('/') + "/"), path.TrimStart('/') + (query ?? string.Empty));
            using var request = new HttpRequestMessage(HttpMethod.Get, uri);
            await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
        }
        catch (Exception ex)
        {
            logger.LogDebug(ex, "Shadow mirror failed for {Path}", path);
        }
    }
}