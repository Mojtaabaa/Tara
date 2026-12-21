using Microsoft.Extensions.DependencyInjection;
using Yarp.ReverseProxy;
using Yarp.ReverseProxy.Health;

namespace TARA.Health;

public static class TaraHealthServiceExtensions
{
    public static IReverseProxyBuilder AddTaraHealthPolicies(this IReverseProxyBuilder builder)
    {
        builder.Services.AddSingleton<IAvailableDestinationsPolicy, TaraHealthyOnlyDestinationsPolicy>();
        return builder;
    }
}