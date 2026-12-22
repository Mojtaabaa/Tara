using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;

namespace TARA.Runtime.Configuration;

/// <summary>P4-03 — optional guard so proxy only serves configured environment id (Test vs Production).</summary>
public sealed class TaraEnvironmentGuardMiddleware(RequestDelegate next, IConfiguration configuration)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var expected = configuration["Tara:Environment:Id"];
        if (string.IsNullOrWhiteSpace(expected))
        {
            await next(context);
            return;
        }

        if (context.Request.Headers.TryGetValue("X-Tara-Environment-Id", out var header) &&
            !string.Equals(header.ToString(), expected, StringComparison.OrdinalIgnoreCase))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await context.Response.WriteAsJsonAsync(new { title = "Environment header mismatch.", code = "environment" });
            return;
        }

        await next(context);
    }
}