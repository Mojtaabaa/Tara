using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace TARA.Node.Agent;

public static class NodeAgentServiceExtensions
{
    public static IServiceCollection AddTaraNodeAgent(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<NodeAgentOptions>(configuration.GetSection("Tara:Node"));
        services.AddHostedService<NodeAgentHostedService>();
        return services;
    }
}