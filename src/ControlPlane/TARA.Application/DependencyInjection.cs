using Microsoft.Extensions.DependencyInjection;

namespace TARA.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddTaraApplication(this IServiceCollection services)
    {
        services.AddScoped<Routing.ClusterService>();
        services.AddScoped<Configuration.ConfigurationPortabilityService>();
        return services;
    }
}