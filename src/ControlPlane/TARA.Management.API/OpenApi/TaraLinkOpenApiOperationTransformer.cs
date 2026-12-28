using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace TARA.Management.API.OpenApi;

/// <summary>
/// Adds the ETag response header to Link operations that return an ETag/If-Match aware representation.
/// Request headers (If-Match, Idempotency-Key) are already documented from controller [FromHeader] parameters.
/// </summary>
public sealed class TaraLinkOpenApiOperationTransformer : IOpenApiOperationTransformer
{
    public Task TransformAsync(
        OpenApiOperation operation,
        OpenApiOperationTransformerContext context,
        CancellationToken cancellationToken)
    {
        var method = context.Description.HttpMethod?.ToUpperInvariant();
        var path = context.Description.RelativePath ?? string.Empty;
        if (method is null)
            return Task.CompletedTask;

        var responses = operation.Responses;
        if (responses is null)
            return Task.CompletedTask;

        if (path.Contains("/link", StringComparison.OrdinalIgnoreCase) &&
            method is "GET" or "POST" or "PUT" or "DELETE")
        {
            if (!responses.ContainsKey("401"))
                responses["401"] = new OpenApiResponse { Description = "Unauthorized" };
            if (!responses.ContainsKey("403"))
                responses["403"] = new OpenApiResponse { Description = "Forbidden" };
        }

        if (!ExposesEtag(path, method))
            return Task.CompletedTask;

        foreach (var code in new[] { "200", "201" })
        {
            if (responses.TryGetValue(code, out var response) &&
                response is OpenApiResponse concrete)
            {
                concrete.Headers ??= new Dictionary<string, IOpenApiHeader>();
                concrete.Headers["ETag"] = new OpenApiHeader
                {
                    Description = "Entity tag for optimistic concurrency (send as If-Match on updates/deletes).",
                    Schema = new OpenApiSchema { Type = JsonSchemaType.String },
                };
            }
        }

        return Task.CompletedTask;
    }

    private static bool ExposesEtag(string path, string method)
    {
        if (path.Contains("/link-settings", StringComparison.OrdinalIgnoreCase))
            return method is "GET" or "PUT";

        if (path.Contains("/security", StringComparison.OrdinalIgnoreCase))
            return method is "GET" or "PUT" or "DELETE" or "POST";

        if (path.Contains("/link-qr-templates", StringComparison.OrdinalIgnoreCase))
            return method is "POST" or "PUT";

        if (path.Contains("/destinations", StringComparison.OrdinalIgnoreCase))
        {
            if (path.EndsWith("/destinations", StringComparison.OrdinalIgnoreCase))
                return method == "POST";
            return method is "GET" or "PUT";
        }

        if (path.Contains("/routing-policy", StringComparison.OrdinalIgnoreCase))
            return method is "GET" or "PUT";

        if (path.Contains("/routing-rules", StringComparison.OrdinalIgnoreCase))
        {
            if (path.EndsWith("/routing-rules", StringComparison.OrdinalIgnoreCase))
                return method == "POST";
            if (path.EndsWith("/reorder", StringComparison.OrdinalIgnoreCase))
                return false;
            return method is "GET" or "PUT";
        }

        if (path.Contains("/experiments", StringComparison.OrdinalIgnoreCase))
        {
            if (path.EndsWith("/experiments", StringComparison.OrdinalIgnoreCase))
                return method == "POST";
            if (path.EndsWith("/analytics", StringComparison.OrdinalIgnoreCase) ||
                path.EndsWith("/conversions", StringComparison.OrdinalIgnoreCase) ||
                path.EndsWith("/winner", StringComparison.OrdinalIgnoreCase))
                return false;
            return method is "GET" or "PUT";
        }

        if (path.Contains("/link-health-policies", StringComparison.OrdinalIgnoreCase))
        {
            if (path.EndsWith("/link-health-policies", StringComparison.OrdinalIgnoreCase))
                return method == "POST";
            return method is "GET" or "PUT";
        }

        if (path.Contains("/link-domains", StringComparison.OrdinalIgnoreCase))
        {
            if (path.EndsWith("/link-domains", StringComparison.OrdinalIgnoreCase))
                return method == "POST";
            if (path.EndsWith("/verify", StringComparison.OrdinalIgnoreCase))
                return method == "POST";
            return method == "PUT";
        }

        if (path.Contains("/link-enterprise-policies", StringComparison.OrdinalIgnoreCase))
        {
            if (path.EndsWith("/link-enterprise-policies", StringComparison.OrdinalIgnoreCase))
                return method == "POST";
            if (path.EndsWith("/effective", StringComparison.OrdinalIgnoreCase) || path.EndsWith("/usage", StringComparison.OrdinalIgnoreCase))
                return false;
            return method is "GET" or "PUT";
        }

        if (path.Contains("/link-applications", StringComparison.OrdinalIgnoreCase))
        {
            if (path.EndsWith("/link-applications", StringComparison.OrdinalIgnoreCase))
                return method == "POST";
            return method is "GET" or "PUT";
        }

        if (path.Contains("/link-api-consumers", StringComparison.OrdinalIgnoreCase))
        {
            if (path.EndsWith("/link-api-consumers", StringComparison.OrdinalIgnoreCase))
                return method == "POST";
            if (path.EndsWith("/rotate", StringComparison.OrdinalIgnoreCase))
                return method == "POST";
            if (path.EndsWith("/activate", StringComparison.OrdinalIgnoreCase) ||
                path.EndsWith("/deactivate", StringComparison.OrdinalIgnoreCase) ||
                path.EndsWith("/revoke", StringComparison.OrdinalIgnoreCase) ||
                path.EndsWith("/usage", StringComparison.OrdinalIgnoreCase))
                return false;
            return method is "GET" or "PUT";
        }

        if (path.Contains("/link-webhooks", StringComparison.OrdinalIgnoreCase))
        {
            if (path.Contains("/deliveries", StringComparison.OrdinalIgnoreCase) ||
                path.EndsWith("/stats", StringComparison.OrdinalIgnoreCase) ||
                path.EndsWith("/test", StringComparison.OrdinalIgnoreCase) ||
                path.EndsWith("/pause", StringComparison.OrdinalIgnoreCase) ||
                path.EndsWith("/resume", StringComparison.OrdinalIgnoreCase) ||
                path.EndsWith("/rotate-secret", StringComparison.OrdinalIgnoreCase))
                return false;
            if (path.EndsWith("/link-webhooks", StringComparison.OrdinalIgnoreCase))
                return method == "POST";
            return method is "GET" or "PUT";
        }

        if (path.Contains("/link-campaigns", StringComparison.OrdinalIgnoreCase))
        {
            if (path.EndsWith("/link-campaigns", StringComparison.OrdinalIgnoreCase))
                return method == "POST";
            if (path.EndsWith("/utm/preview", StringComparison.OrdinalIgnoreCase) ||
                path.EndsWith("/utm/apply", StringComparison.OrdinalIgnoreCase) ||
                path.EndsWith("/analytics", StringComparison.OrdinalIgnoreCase) ||
                path.EndsWith("/duplicate", StringComparison.OrdinalIgnoreCase) ||
                path.EndsWith("/links", StringComparison.OrdinalIgnoreCase))
                return false;
            if (path.Contains("/links/", StringComparison.OrdinalIgnoreCase))
                return false;
            if (path.EndsWith("/schedule", StringComparison.OrdinalIgnoreCase) ||
                path.EndsWith("/activate", StringComparison.OrdinalIgnoreCase) ||
                path.EndsWith("/pause", StringComparison.OrdinalIgnoreCase) ||
                path.EndsWith("/complete", StringComparison.OrdinalIgnoreCase) ||
                path.EndsWith("/archive", StringComparison.OrdinalIgnoreCase))
                return method == "POST";
            return method is "GET" or "PUT";
        }

        if (path.Contains("/link-notification-rules", StringComparison.OrdinalIgnoreCase))
        {
            if (path.EndsWith("/link-notification-rules", StringComparison.OrdinalIgnoreCase))
                return method == "POST";
            return method is "GET" or "PUT";
        }

        if (path.Contains("/link-scheduled-reports", StringComparison.OrdinalIgnoreCase))
        {
            if (path.EndsWith("/link-scheduled-reports", StringComparison.OrdinalIgnoreCase))
                return method == "POST";
            if (path.Contains("/runs", StringComparison.OrdinalIgnoreCase) ||
                path.EndsWith("/pause", StringComparison.OrdinalIgnoreCase) ||
                path.EndsWith("/resume", StringComparison.OrdinalIgnoreCase) ||
                path.EndsWith("/run", StringComparison.OrdinalIgnoreCase))
                return false;
            return method is "GET" or "PUT";
        }

        if (path.Contains("/ownership", StringComparison.OrdinalIgnoreCase))
            return false;

        if (!path.Contains("/links", StringComparison.OrdinalIgnoreCase))
            return false;

        if (path.EndsWith("/links", StringComparison.OrdinalIgnoreCase))
            return method is "POST";
        if (path.EndsWith("/enable", StringComparison.OrdinalIgnoreCase) ||
            path.EndsWith("/disable", StringComparison.OrdinalIgnoreCase) ||
            path.EndsWith("/restore", StringComparison.OrdinalIgnoreCase) ||
            path.EndsWith("/duplicate", StringComparison.OrdinalIgnoreCase))
            return method == "POST";

        return method is "GET" or "PUT";
    }
}
