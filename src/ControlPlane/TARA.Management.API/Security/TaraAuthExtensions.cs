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
        services.AddSingleton<IAuthorizationHandler, LinkPermissionAuthorizationHandler>();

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

            AddLinkPermissionPolicy(options, LinkPolicies.View, LinkPermissions.View);
            AddLinkPermissionPolicy(options, LinkPolicies.Create, LinkPermissions.Create);
            AddLinkPermissionPolicy(options, LinkPolicies.Update, LinkPermissions.Update);
            AddLinkPermissionPolicy(options, LinkPolicies.Delete, LinkPermissions.Delete);
            AddLinkPermissionPolicy(options, LinkPolicies.Restore, LinkPermissions.Restore);
            AddLinkPermissionPolicy(options, LinkPolicies.Enable, LinkPermissions.Enable);
            AddLinkPermissionPolicy(options, LinkPolicies.Disable, LinkPermissions.Disable);
            AddLinkPermissionPolicy(options, LinkPolicies.Bulk, LinkPermissions.BulkManage);
            AddLinkPermissionPolicy(options, LinkPolicies.DomainsView, LinkPermissions.DomainsView);
            AddLinkPermissionPolicy(options, LinkPolicies.DomainsManage, LinkPermissions.DomainsManage);
            AddLinkPermissionPolicy(options, LinkPolicies.DomainsVerify, LinkPermissions.DomainsVerify);
            AddLinkPermissionPolicy(options, LinkPolicies.AnalyticsView, LinkPermissions.AnalyticsView);
            AddLinkPermissionPolicy(options, LinkPolicies.AnalyticsExport, LinkPermissions.AnalyticsExport);
            AddLinkPermissionPolicy(options, LinkPolicies.QrCode, LinkPermissions.QrCodeGenerate);
            AddLinkPermissionPolicy(options, LinkPolicies.SettingsManage, LinkPermissions.SettingsManage);
            AddLinkPermissionPolicy(options, LinkPolicies.Purge, LinkPermissions.Purge);
            AddLinkPermissionPolicy(options, LinkPolicies.SecurityManage, LinkPermissions.SecurityManage);
            AddLinkPermissionPolicy(options, LinkPolicies.RoutingView, LinkPermissions.RoutingView);
            AddLinkPermissionPolicy(options, LinkPolicies.RoutingManage, LinkPermissions.RoutingManage);
            AddLinkPermissionPolicy(options, LinkPolicies.RoutingPublish, LinkPermissions.RoutingPublish);
            AddLinkPermissionPolicy(options, LinkPolicies.CampaignsManage, LinkPermissions.CampaignsManage);
            AddLinkPermissionPolicy(options, LinkPolicies.ExperimentsManage, LinkPermissions.ExperimentsManage);
            AddLinkPermissionPolicy(options, LinkPolicies.TenantsManage, LinkPermissions.TenantsManage);
            AddLinkPermissionPolicy(options, LinkPolicies.IntegrationsManage, LinkPermissions.IntegrationsManage);
            AddLinkPermissionPolicy(options, LinkPolicies.WebhooksManage, LinkPermissions.WebhooksManage);
        });

        return services;
    }

    public static IApplicationBuilder UseTaraAuditLogging(this IApplicationBuilder app) =>
        app.UseMiddleware<AuditLoggingMiddleware>();

    public static IApplicationBuilder UseTaraActivityLogging(this IApplicationBuilder app) =>
        app.UseMiddleware<ActivityLoggingMiddleware>();

    public static IApplicationBuilder UseTaraExceptionLogging(this IApplicationBuilder app) =>
        app.UseMiddleware<ExceptionLoggingMiddleware>();

    private static void AddLinkPermissionPolicy(
        Microsoft.AspNetCore.Authorization.AuthorizationOptions options,
        string policyName,
        string permission)
    {
        options.AddPolicy(policyName, policy => policy
            .RequireAuthenticatedUser()
            .AddRequirements(new LinkPermissionRequirement(permission)));
    }
}