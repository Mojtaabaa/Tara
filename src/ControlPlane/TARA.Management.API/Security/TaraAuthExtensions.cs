using System.Text;
using Microsoft.AspNetCore.Authentication.Cookies;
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

        services.Configure<TaraOidcOptions>(configuration.GetSection(TaraOidcOptions.SectionName));

        var oidc = configuration.GetSection(TaraOidcOptions.SectionName);
        if (oidc.GetValue("Enabled", false))
        {
            var authority = oidc["Authority"];
            var clientId = oidc["ClientId"];
            if (string.IsNullOrWhiteSpace(authority) || string.IsNullOrWhiteSpace(clientId))
            {
                throw new InvalidOperationException("Tara:Oidc:Enabled requires Authority and ClientId.");
            }

            auth.AddCookie(TaraOidcOptions.HandoffScheme, options =>
            {
                options.Cookie.Name = "TARA.Oidc.Handoff";
                options.Cookie.HttpOnly = true;
                options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
                options.ExpireTimeSpan = TimeSpan.FromMinutes(5);
                options.SlidingExpiration = false;
            });

            auth.AddOpenIdConnect("Oidc", options =>
            {
                options.Authority = authority;
                options.ClientId = clientId;
                options.ClientSecret = oidc["ClientSecret"];
                options.ResponseType = OpenIdConnectResponseType.Code;
                options.SaveTokens = false;
                options.GetClaimsFromUserInfoEndpoint = true;
                options.SignInScheme = TaraOidcOptions.HandoffScheme;
                options.CallbackPath = oidc.GetValue("CallbackPath", "/api/v1/auth/oidc/callback");
                options.Scope.Clear();
                options.Scope.Add("openid");
                options.Scope.Add("profile");
                options.Scope.Add("email");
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

    public static IApplicationBuilder UseTaraActivityLogging(this IApplicationBuilder app) =>
        app.UseMiddleware<ActivityLoggingMiddleware>();

    public static IApplicationBuilder UseTaraExceptionLogging(this IApplicationBuilder app) =>
        app.UseMiddleware<ExceptionLoggingMiddleware>();
}