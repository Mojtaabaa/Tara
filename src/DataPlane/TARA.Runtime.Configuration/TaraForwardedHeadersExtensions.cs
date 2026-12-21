using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.DependencyInjection;
using Yarp.ReverseProxy;
using Yarp.ReverseProxy.Transforms;

namespace TARA.Runtime.Configuration;

public static class TaraForwardedHeadersExtensions
{
    private static readonly string[] StripFromClient =
    [
        "X-Forwarded-For",
        "X-Forwarded-Proto",
        "X-Forwarded-Host",
        "X-Forwarded-Prefix",
        "X-Real-IP",
        "Forwarded",
    ];

    public static IServiceCollection AddTaraForwardedHeaders(this IServiceCollection services)
    {
        services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor
                | ForwardedHeaders.XForwardedProto
                | ForwardedHeaders.XForwardedHost;
            options.KnownIPNetworks.Clear();
            options.KnownProxies.Clear();
        });

        return services;
    }

    public static IApplicationBuilder UseTaraSpoofedForwardedHeaderSanitizer(this IApplicationBuilder app) =>
        app.Use(async (context, next) =>
        {
            foreach (var header in StripFromClient)
            {
                context.Request.Headers.Remove(header);
            }

            await next(context);
        });

    public static IReverseProxyBuilder AddTaraUpstreamForwardedHeaders(this IReverseProxyBuilder builder)
    {
        builder.AddTransforms(transforms =>
        {
            transforms.AddRequestTransform(context =>
            {
                var request = context.HttpContext.Request;
                var remoteIp = context.HttpContext.Connection.RemoteIpAddress?.ToString();
                if (!string.IsNullOrWhiteSpace(remoteIp))
                {
                    context.ProxyRequest.Headers.Remove("X-Forwarded-For");
                    context.ProxyRequest.Headers.TryAddWithoutValidation("X-Forwarded-For", remoteIp);
                }

                var scheme = request.Scheme;
                var host = request.Host.Value;
                if (!string.IsNullOrWhiteSpace(scheme))
                {
                    context.ProxyRequest.Headers.Remove("X-Forwarded-Proto");
                    context.ProxyRequest.Headers.TryAddWithoutValidation("X-Forwarded-Proto", scheme);
                }

                if (!string.IsNullOrWhiteSpace(host))
                {
                    context.ProxyRequest.Headers.Remove("X-Forwarded-Host");
                    context.ProxyRequest.Headers.TryAddWithoutValidation("X-Forwarded-Host", host);
                }

                return ValueTask.CompletedTask;
            });
        });

        return builder;
    }
}