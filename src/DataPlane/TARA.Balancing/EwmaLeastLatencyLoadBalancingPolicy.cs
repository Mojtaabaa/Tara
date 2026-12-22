using Microsoft.AspNetCore.Http;
using Yarp.ReverseProxy.LoadBalancing;
using Yarp.ReverseProxy.Model;

namespace TARA.Balancing;

/// <summary>P3-10 — pick destination with lowest EWMA latency (warmup defaults to reduce oscillation).</summary>
public sealed class EwmaLeastLatencyLoadBalancingPolicy(EwmaLatencyStore latency) : ILoadBalancingPolicy
{
    public string Name => "EwmaLeastLatency";

    public DestinationState? PickDestination(
        HttpContext context,
        ClusterState cluster,
        IReadOnlyList<DestinationState> availableDestinations)
    {
        if (availableDestinations.Count == 0)
        {
            return null;
        }

        DestinationState? winner = null;
        var best = double.MaxValue;
        foreach (var destination in availableDestinations)
        {
            var score = latency.GetOrWarmup(destination.DestinationId);
            if (score < best)
            {
                best = score;
                winner = destination;
            }
        }

        if (winner is not null)
        {
            context.Items["Tara.Ewma.DestinationId"] = winner.DestinationId;
        }

        return winner;
    }
}