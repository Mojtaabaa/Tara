using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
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
        services.AddSingleton<JwtTokenService>();

        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = section["Issuer"] ?? "TARA",
                    ValidateAudience = true,
                    ValidAudience = section["Audience"] ?? "TARA.Console",
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)),
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromMinutes(2),
                };
            });

        services.AddAuthorization(options =>
        {
            options.AddPolicy(
                TaraPolicies.Viewer,
                policy => policy.RequireRole(TaraRoles.Viewer, TaraRoles.Admin));

            options.AddPolicy(
                TaraPolicies.Admin,
                policy => policy.RequireRole(TaraRoles.Admin));
        });

        return services;
    }

    public static IApplicationBuilder UseTaraAuditLogging(this IApplicationBuilder app) =>
        app.UseMiddleware<AuditLoggingMiddleware>();
}