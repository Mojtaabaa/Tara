using System.Collections.Concurrent;
using Microsoft.AspNetCore.Http;
using Yarp.ReverseProxy.LoadBalancing;
using Yarp.ReverseProxy.Model;

namespace TARA.Balancing;

/// <summary>Picks destination with lowest (in-flight picks / weight) ratio (P2-07 approximation).</summary>
public sealed class WeightedLeastRequestsLoadBalancingPolicy : ILoadBalancingPolicy
{
    private readonly ConcurrentDictionary<string, int> _inFlight = new(StringComparer.Ordinal);

    public string Name => "WeightedLeastRequests";

    public DestinationState? PickDestination(
        HttpContext context,
        ClusterState cluster,
        IReadOnlyList<DestinationState> availableDestinations)
    {
        if (availableDestinations.Count == 0)
        {
            return null;
        }

        if (availableDestinations.Count == 1)
        {
            return availableDestinations[0];
        }

        DestinationState? winner = null;
        var bestScore = double.MaxValue;

        foreach (var destination in availableDestinations)
        {
            var weight = DestinationWeight.Read(destination);
            var load = _inFlight.GetOrAdd(destination.DestinationId, static _ => 0);
            var score = load / (double)weight;
            if (score < bestScore)
            {
                bestScore = score;
                winner = destination;
            }
        }

        if (winner is not null)
        {
            _inFlight.AddOrUpdate(winner.DestinationId, 1, static (_, current) => current + 1);
        }

        return winner;
    }
}