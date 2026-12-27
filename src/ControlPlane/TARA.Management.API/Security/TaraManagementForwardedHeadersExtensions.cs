using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.HttpOverrides;
using TARA.Runtime.Configuration;

namespace TARA.Management.API.Security;

/// <summary>
/// Independent, opt-in and fail-closed trusted-proxy configuration for Management API.
/// Defaults to disabled; only explicit proxies/networks in Tara:Management:ForwardedHeaders are trusted.
/// </summary>
public static class TaraManagementForwardedHeadersExtensions
{
    public const string SectionName = "Tara:Management:ForwardedHeaders";

    public static IApplicationBuilder UseTaraManagementForwardedHeaders(this IApplicationBuilder app)
    {
        var policy = app.ApplicationServices.GetRequiredService<TaraForwardedHeadersPolicy>();
        if (!policy.Enabled)
            return app;

        var options = new ForwardedHeadersOptions();
        policy.ApplyTo(options);
        return app.UseForwardedHeaders(options);
    }
}
