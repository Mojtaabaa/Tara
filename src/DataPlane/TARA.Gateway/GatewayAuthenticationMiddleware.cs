using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using TARA.Common.Security;
using TARA.Contracts.Security;
using Yarp.ReverseProxy.Model;

namespace TARA.Gateway;

public sealed class GatewayAuthenticationMiddleware(
    RequestDelegate next,
    TaraGatewayPolicyProvider policies,
    IConfiguration configuration)
{
    public const string ApiKeyHeaderName = "X-Api-Key";
    public const string TenantItemKey = "Tara.Gateway.Tenant";

    public async Task InvokeAsync(HttpContext context)
    {
        var route = context.GetReverseProxyFeature()?.Route;
        var routeId = route?.Config.RouteId;
        routeId ??= InferRouteIdFromPath(context.Request.Path);
        var policy = policies.ResolveRoutePolicy(routeId);
        var security = policy?.Security;
        if (security is null || !security.RequireAuthentication)
        {
            await next(context);
            return;
        }

        var clientIp = context.Connection.RemoteIpAddress ?? IPAddress.Loopback;
        if (!GatewayIpMatcher.IsAllowed(clientIp, security.AllowedIpCidrs, security.DeniedIpCidrs))
        {
            await WriteUnauthorizedAsync(context, "ip_denied");
            return;
        }

        string? tenantKey = null;
        if (security.AllowApiKey && TryValidateApiKey(context, out tenantKey))
        {
            if (!IsTenantAllowed(policies.Current, tenantKey))
            {
                await WriteUnauthorizedAsync(context, "tenant_disabled");
                return;
            }

            context.Items[TenantItemKey] = tenantKey;
            await next(context);
            return;
        }

        if (security.AllowJwt && TryValidateJwt(context, out tenantKey))
        {
            if (!IsTenantAllowed(policies.Current, tenantKey))
            {
                await WriteUnauthorizedAsync(context, "tenant_disabled");
                return;
            }

            context.Items[TenantItemKey] = tenantKey;
            await next(context);
            return;
        }

        await WriteUnauthorizedAsync(context, "auth_required");
    }

    private bool TryValidateApiKey(HttpContext context, out string? tenantKey)
    {
        tenantKey = null;
        if (!context.Request.Headers.TryGetValue(ApiKeyHeaderName, out var header) ||
            string.IsNullOrWhiteSpace(header))
        {
            return false;
        }

        var plain = header.ToString();
        var doc = policies.Current;
        var hash = GatewayApiKeyHasher.Hash(plain, doc.ApiKeySalt);
        var entry = doc.ApiKeys.FirstOrDefault(k => string.Equals(k.KeyHash, hash, StringComparison.OrdinalIgnoreCase));
        if (entry is null)
        {
            return false;
        }

        tenantKey = entry.TenantExternalKey;
        return true;
    }

    private bool TryValidateJwt(HttpContext context, out string? tenantKey)
    {
        tenantKey = null;
        var auth = context.Request.Headers.Authorization.ToString();
        if (!auth.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var token = auth["Bearer ".Length..].Trim();
        var doc = policies.Current;
        var signingKey = configuration["Tara:Jwt:SigningKey"];
        if (string.IsNullOrWhiteSpace(signingKey))
        {
            return false;
        }

        var parameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = doc.Jwt.Issuer,
            ValidateAudience = true,
            ValidAudience = doc.Jwt.Audience,
            ValidateLifetime = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)),
            ClockSkew = TimeSpan.FromMinutes(1),
        };

        try
        {
            var principal = new JwtSecurityTokenHandler().ValidateToken(token, parameters, out var validated);
            if (validated is JwtSecurityToken jwt &&
                !string.IsNullOrEmpty(jwt.Id) &&
                policies.Current.RevokedJwtIds.Contains(jwt.Id))
            {
                return false;
            }

            tenantKey = principal.FindFirstValue(TaraClaimTypes.TenantExternalKey);
            context.User = principal;
            return true;
        }
        catch
        {
            return false;
        }
    }

    internal static string? InferRouteIdFromPath(PathString path)
    {
        var value = path.Value;
        if (string.IsNullOrEmpty(value))
        {
            return null;
        }

        if (value.StartsWith("/service-b", StringComparison.OrdinalIgnoreCase))
        {
            return "path-service-b";
        }

        return null;
    }

    private static bool IsTenantAllowed(GatewayPolicyDocument doc, string? tenantKey)
    {
        if (string.IsNullOrWhiteSpace(tenantKey) || doc.EnabledTenants.Count == 0)
        {
            return true;
        }

        return doc.EnabledTenants.Contains(tenantKey, StringComparer.OrdinalIgnoreCase);
    }

    private static Task WriteUnauthorizedAsync(HttpContext context, string code)
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        context.Response.Headers["WWW-Authenticate"] = "Bearer";
        return context.Response.WriteAsJsonAsync(new { title = "Gateway authentication failed.", code });
    }
}