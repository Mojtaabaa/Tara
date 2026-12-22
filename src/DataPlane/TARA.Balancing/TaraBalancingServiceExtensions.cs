using Microsoft.Extensions.DependencyInjection;
using Yarp.ReverseProxy;
using Yarp.ReverseProxy.LoadBalancing;

namespace TARA.Balancing;

public static class TaraBalancingServiceExtensions
{
    public static IReverseProxyBuilder AddTaraBalancingPolicies(this IReverseProxyBuilder builder)
    {
        builder.Services.AddSingleton<ILoadBalancingPolicy, WeightedRoundRobinLoadBalancingPolicy>();
        builder.Services.AddSingleton<ILoadBalancingPolicy, IpHashLoadBalancingPolicy>();
        builder.Services.AddSingleton<ILoadBalancingPolicy, ConsistentHashLoadBalancingPolicy>();
        builder.Services.AddSingleton<ILoadBalancingPolicy, WeightedLeastRequestsLoadBalancingPolicy>();
        builder.Services.AddSingleton<EwmaLatencyStore>();
        builder.Services.AddSingleton<ILoadBalancingPolicy, EwmaLeastLatencyLoadBalancingPolicy>();
        builder.Services.AddSingleton<IntelligenceRuntimeStore>();
        builder.Services.AddSingleton<ILoadBalancingPolicy, AdaptiveWeightedLoadBalancingPolicy>();
        builder.Services.AddSingleton<ILoadBalancingPolicy, ResourceAwareLoadBalancingPolicy>();
        return builder;
    }
}