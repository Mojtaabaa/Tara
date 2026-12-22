using Microsoft.Extensions.Configuration;

namespace TARA.Gateway;

public sealed class TaraTenantIsolationMiddleware(RequestDelegate next, IConfiguration configuration)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var path = context.Request.Path.Value ?? string.Empty;
        var rules = configuration.GetSection("Tara:Routing:TenantIsolation").Get<Dictionary<string, string>>() ?? [];
        if (rules.Count == 0)
        {
            await next(context);
            return;
        }

        foreach (var pair in rules)
        {
            if (!path.StartsWith(pair.Key, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var requiredTenant = pair.Value?.Trim();
            if (string.IsNullOrEmpty(requiredTenant))
            {
                break;
            }

            var actual = context.Items[GatewayAuthenticationMiddleware.TenantItemKey] as string;
            if (!string.Equals(requiredTenant, actual, StringComparison.OrdinalIgnoreCase))
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                await context.Response.WriteAsJsonAsync(new
                {
                    title = "Tenant route isolation violation.",
                    code = "tenant_isolation",
                });
                return;
            }

            break;
        }

        await next(context);
    }
}