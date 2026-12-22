using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.AspNetCore.Authorization;
using Microsoft.IdentityModel.Tokens;
using TARA.Contracts.Security;

namespace TARA.Management.API.Security;

public static class TaraAuthExtensions
{
    public static IServiceCollection AddTaraJwtAuth(this IServiceCollection services, IConfiguration configuration)
    {
        var section = configuration.GetSection("Tara:Jwt");
        var signingKey = section["SigningKey"]
            ?? "dev-only-signing-key-change-in-production-min-32-chars!!";

        services.AddSingleton<DevAuthUserStore>();
        services.AddSingleton<DevAuthNodeStore>();
        services.AddSingleton<JwtTokenService>();
        services.AddHttpContextAccessor();
        services.AddSingleton<IAuthorizationHandler, NodeSelfAuthorizationHandler>();

        var auth = services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = section["Issuer"] ?? "TARA",
                    ValidateAudience = true,
                    ValidAudiences =
                    [
                        section["Audience"] ?? "TARA.Console",
                        section["NodeAudience"] ?? "TARA.Node",
                    ],
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)),
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromMinutes(2),
                };
            });

        var oidc = configuration.GetSection("Tara:Oidc");
        if (oidc.GetValue("Enabled", false))
        {
            var authority = oidc["Authority"];
            var clientId = oidc["ClientId"];
            if (string.IsNullOrWhiteSpace(authority) || string.IsNullOrWhiteSpace(clientId))
            {
                throw new InvalidOperationException("Tara:Oidc:Enabled requires Authority and ClientId.");
            }

            auth.AddOpenIdConnect("Oidc", options =>
            {
                options.Authority = authority;
                options.ClientId = clientId;
                options.ClientSecret = oidc["ClientSecret"];
                options.ResponseType = OpenIdConnectResponseType.Code;
                options.SaveTokens = true;
                options.GetClaimsFromUserInfoEndpoint = true;
            });
        }

        services.AddAuthorization(options =>
        {
            options.AddPolicy(
                TaraPolicies.Viewer,
                policy => policy.RequireRole(TaraRoles.Viewer, TaraRoles.Admin, TaraRoles.TenantOperator));

            options.AddPolicy(
                TaraPolicies.Admin,
                policy => policy.RequireRole(TaraRoles.Admin));

            options.AddPolicy(
                TaraPolicies.TenantGateway,
                policy => policy.RequireRole(TaraRoles.Admin, TaraRoles.TenantOperator));

            options.AddPolicy(
                TaraPolicies.Node,
                policy => policy
                    .RequireRole(TaraRoles.Node)
                    .AddRequirements(new NodeSelfRequirement()));
        });

        return services;
    }

    public static IApplicationBuilder UseTaraAuditLogging(this IApplicationBuilder app) =>
        app.UseMiddleware<AuditLoggingMiddleware>();
}