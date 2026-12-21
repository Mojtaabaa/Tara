using Microsoft.Extensions.DependencyInjection;

namespace TARA.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddTaraApplication(this IServiceCollection services)
    {
        return services;
    }
}