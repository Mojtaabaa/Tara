using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TARA.Contracts.Nodes;

namespace TARA.Node.Agent;

public static class NodeAgentServiceExtensions
{
    public static IServiceCollection AddTaraNodeAgent(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<NodeAgentOptions>(configuration.GetSection("Tara:Node"));
        services.AddSingleton<INodeDestinationProbeProvider, EmptyNodeDestinationProbeProvider>();
        services.AddHostedService<NodeAgentHostedService>();
        return services;
    }
}