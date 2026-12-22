using System.Collections.Concurrent;
using Microsoft.AspNetCore.Http;
using Yarp.ReverseProxy.LoadBalancing;
using Yarp.ReverseProxy.Model;

namespace TARA.Balancing;

/// <summary>P5-01 — smooth WRR using EWMA-informed effective weights with shadow mode and overrides.</summary>
public sealed class AdaptiveWeightedLoadBalancingPolicy(
    EwmaLatencyStore latency,
    IntelligenceRuntimeStore intelligence) : ILoadBalancingPolicy
{
    private readonly ConcurrentDictionary<string, ClusterScheduler> _schedulers = new(StringComparer.Ordinal);

    public string Name => "AdaptiveWeighted";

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
            context.Items["Tara.Ewma.DestinationId"] = availableDestinations[0].DestinationId;
            return availableDestinations[0];
        }

        var latencies = availableDestinations
            .Select(d => latency.GetOrWarmup(d.DestinationId))
            .OrderBy(v => v)
            .ToArray();
        var median = latencies[latencies.Length / 2];

        var weights = availableDestinations
            .Select(d => intelligence.ResolveAdaptiveWeight(
                cluster.ClusterId,
                d.DestinationId,
                DestinationWeight.Read(d),
                latency.GetOrWarmup(d.DestinationId),
                median))
            .ToArray();

        var scheduler = _schedulers.GetOrAdd(cluster.ClusterId, _ => new ClusterScheduler());
        var picked = scheduler.Pick(availableDestinations, weights);
        if (picked is not null)
        {
            context.Items["Tara.Ewma.DestinationId"] = picked.DestinationId;
        }

        return picked;
    }

    private sealed class ClusterScheduler
    {
        private readonly object _gate = new();
        private readonly Dictionary<string, int> _currentWeights = new(StringComparer.Ordinal);

        public DestinationState Pick(IReadOnlyList<DestinationState> destinations, IReadOnlyList<int> weights)
        {
            lock (_gate)
            {
                var totalWeight = weights.Sum();
                if (totalWeight <= 0)
                {
                    return destinations[0];
                }

                var winner = destinations[0];
                var highest = int.MinValue;
                for (var i = 0; i < destinations.Count; i++)
                {
                    var weight = weights[i];
                    var destination = destinations[i];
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