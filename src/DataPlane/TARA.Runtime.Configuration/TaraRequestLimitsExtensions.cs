using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http.Timeouts;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Yarp.ReverseProxy;

namespace TARA.Runtime.Configuration;

public static class TaraRequestLimitsExtensions
{
    public static IServiceCollection AddTaraRequestLimits(
        this IServiceCollection services,
        IConfiguration configuration,
        IReverseProxyBuilder? reverseProxyBuilder = null)
    {
        var options = configuration.GetSection(TaraRequestLimitsOptions.SectionName).Get<TaraRequestLimitsOptions>()
            ?? new TaraRequestLimitsOptions();
        services.Configure<TaraRequestLimitsOptions>(configuration.GetSection(TaraRequestLimitsOptions.SectionName));

        services.Configure<KestrelServerOptions>(kestrel =>
        {
            kestrel.Limits.MaxRequestBodySize = options.MaxRequestBodyBytes;
            kestrel.Limits.MaxRequestHeadersTotalSize = options.MaxRequestHeadersTotalBytes;
        });

        services.AddRequestTimeouts(timeoutOptions =>
        {
            timeoutOptions.AddPolicy("TaraDefault", TimeSpan.FromSeconds(options.RequestTimeoutSeconds));
        });

        if (reverseProxyBuilder is not null)
        {
            reverseProxyBuilder.ConfigureHttpClient((_, handler) =>
            {
                handler.ConnectTimeout = TimeSpan.FromSeconds(options.OutboundConnectTimeoutSeconds);
            });
        }

        return services;
    }

    public static IApplicationBuilder UseTaraRequestLimits(this IApplicationBuilder app) =>
        app.UseRequestTimeouts();
}