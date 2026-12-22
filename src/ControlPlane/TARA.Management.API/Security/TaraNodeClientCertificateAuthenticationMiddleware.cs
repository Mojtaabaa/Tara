using Microsoft.Extensions.Options;
using TARA.Contracts;

namespace TARA.Management.API.Security;

public sealed class TaraNodeClientCertificateAuthenticationMiddleware(
    RequestDelegate next,
    IOptions<TaraNodeMtlsOptions> options)
{
    public async Task InvokeAsync(HttpContext context, NodeMtlsValidator validator)
    {
        var settings = options.Value;
        if (settings.Enabled &&
            settings.AllowClientCertificateAuthentication &&
            context.Request.Path.Value?.StartsWith(
                $"{ApiRoutes.ManagementApiBase}/nodes/",
                StringComparison.OrdinalIgnoreCase) == true &&
            context.User.Identity?.IsAuthenticated != true)
        {
            var certificate = await context.Connection.GetClientCertificateAsync(context.RequestAborted);
            if (certificate is not null)
            {
                var principal = await validator.TryCreatePrincipalAsync(certificate, context.RequestAborted);
                if (principal is not null)
                {
                    context.User = principal;
                }
            }
        }

        await next(context);
    }
}