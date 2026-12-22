using Microsoft.AspNetCore.Server.Kestrel.Https;

namespace TARA.Management.API.Security;

public static class TaraNodeMtlsExtensions
{
    public static IServiceCollection AddTaraNodeMtls(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<TaraNodeMtlsOptions>(configuration.GetSection(TaraNodeMtlsOptions.SectionName));
        services.AddScoped<NodeMtlsValidator>();
        return services;
    }

    public static IWebHostBuilder ConfigureTaraNodeMtlsKestrel(this IWebHostBuilder webHost)
    {
        return webHost.ConfigureKestrel((context, serverOptions) =>
        {
            var mtls = context.Configuration.GetSection(TaraNodeMtlsOptions.SectionName).Get<TaraNodeMtlsOptions>();
            if (mtls?.Enabled != true)
            {
                return;
            }

            serverOptions.ConfigureHttpsDefaults(httpsOptions =>
            {
                httpsOptions.ClientCertificateMode = mtls.RequireClientCertificate
                    ? ClientCertificateMode.RequireCertificate
                    : ClientCertificateMode.AllowCertificate;
                if (mtls.AllowInvalidClientCertificateChain)
                {
                    httpsOptions.ClientCertificateValidation = static (_, _, _) => true;
                }
            });
        });
    }

    public static IApplicationBuilder UseTaraNodeClientCertificateAuthentication(this IApplicationBuilder app) =>
        app.UseMiddleware<TaraNodeClientCertificateAuthenticationMiddleware>();
}