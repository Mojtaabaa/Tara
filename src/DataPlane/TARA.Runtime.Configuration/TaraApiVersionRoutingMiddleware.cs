using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;

namespace TARA.Runtime.Configuration;

/// <summary>P4-03 — reject when path requires API version header and value mismatches.</summary>
public sealed class TaraApiVersionRoutingMiddleware(RequestDelegate next, IConfiguration configuration)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var rules = configuration.GetSection("Tara:Routing:ApiVersions").Get<Dictionary<string, string>>() ?? [];
        if (rules.Count == 0)
        {
            await next(context);
            return;
        }

        var path = context.Request.Path.Value ?? string.Empty;
        foreach (var pair in rules)
        {
            if (!path.StartsWith(pair.Key, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var expected = pair.Value?.Trim();
            if (string.IsNullOrEmpty(expected))
            {
                break;
            }

            if (!context.Request.Headers.TryGetValue("X-Api-Version", out var header) ||
                !string.Equals(header.ToString(), expected, StringComparison.OrdinalIgnoreCase))
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                await context.Response.WriteAsJsonAsync(new
                {
                    title = "API version not supported for this route.",
                    code = "api_version",
                    expected,
                });
                return;
            }

            break;
        }

        await next(context);
    }
}