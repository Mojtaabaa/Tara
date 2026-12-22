using Microsoft.AspNetCore.Http;
using Yarp.ReverseProxy.LoadBalancing;
using Yarp.ReverseProxy.Model;

namespace TARA.Balancing;

/// <summary>P5-02 — route to lowest reported CPU/memory when metrics are fresh; fallback to weighted round robin.</summary>
public sealed class ResourceAwareLoadBalancingPolicy(IntelligenceRuntimeStore intelligence) : ILoadBalancingPolicy
{
    private readonly WeightedRoundRobinLoadBalancingPolicy _fallback = new();

    public string Name => "ResourceAware";

    public DestinationState? PickDestination(
        HttpContext context,
        ClusterState cluster,
        IReadOnlyList<DestinationState> availableDestinations)
    {
        if (availableDestinations.Count == 0)
        {
            return null;
        }

        var ids = availableDestinations.Select(d => d.DestinationId).ToArray();
        if (intelligence.TryPickResourceIndex(cluster.ClusterId, ids, out var index) &&
            index >= 0 && index < availableDestinations.Count)
        {
            var winner = availableDestinations[index];
            context.Items["Tara.Ewma.DestinationId"] = winner.DestinationId;
            return winner;
        }

        return _fallback.PickDestination(context, cluster, availableDestinations);
    }
}