using System.Collections.Concurrent;
using Microsoft.AspNetCore.Http;
using Yarp.ReverseProxy.LoadBalancing;
using Yarp.ReverseProxy.Model;

namespace TARA.Balancing;

/// <summary>
/// Smooth weighted round-robin for destination metadata Weight 1..100 (SRS P1-05).
/// </summary>
public sealed class WeightedRoundRobinLoadBalancingPolicy : ILoadBalancingPolicy
{
    private readonly ConcurrentDictionary<string, ClusterScheduler> _schedulers = new(StringComparer.Ordinal);

    public string Name => "WeightedRoundRobin";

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

        var scheduler = _schedulers.GetOrAdd(cluster.ClusterId, _ => new ClusterScheduler());
        return scheduler.Pick(availableDestinations);
    }

    private sealed class ClusterScheduler
    {
        private readonly object _gate = new();
        private readonly Dictionary<string, int> _currentWeights = new(StringComparer.Ordinal);

        public DestinationState Pick(IReadOnlyList<DestinationState> destinations)
        {
            lock (_gate)
            {
                var totalWeight = 0;
                foreach (var destination in destinations)
                {
                    totalWeight += DestinationWeight.Read(destination);
                }

                if (totalWeight <= 0)
                {
                    return destinations[0];
                }

                var winner = destinations[0];
                var highest = int.MinValue;
                foreach (var destination in destinations)
                {
                    var weight = DestinationWeight.Read(destination);
                    var current = _currentWeights.TryGetValue(destination.DestinationId, out var value) ? value : 0;
                    current += weight;
                    _currentWeights[destination.DestinationId] = current;

                    if (current > highest)
                    {
                        highest = current;
                        winner = destination;
                    }
                }

                _currentWeights[winner.DestinationId] =
                    _currentWeights.GetValueOrDefault(winner.DestinationId) - totalWeight;
                return winner;
            }
        }
    }
}