using Microsoft.Extensions.DependencyInjection;
using TARA.Application.Console;

namespace TARA.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddTaraApplication(this IServiceCollection services)
    {
        services.AddScoped<Routing.ClusterService>();
        services.AddScoped<Routing.RouteService>();
        services.AddScoped<Snapshots.EnvironmentRouteCatalog>();
        services.AddScoped<Configuration.ConfigurationPortabilityService>();
        services.AddSingleton<ConsoleUserProfileService>();
        services.AddSingleton<ConsoleSettingsService>();
        return services;
    }
}