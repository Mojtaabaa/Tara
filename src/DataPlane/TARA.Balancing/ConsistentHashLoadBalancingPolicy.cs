using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Http;
using Yarp.ReverseProxy.LoadBalancing;
using Yarp.ReverseProxy.Model;

namespace TARA.Balancing;

/// <summary>Rendezvous hashing for sticky routing (SRS P2-07) — stable when destinations are removed.</summary>
public sealed class ConsistentHashLoadBalancingPolicy : ILoadBalancingPolicy
{
    public const string HashHeader = "X-Tara-Consistent-Hash-Key";

    public string Name => "ConsistentHash";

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

        var hashKey = ResolveHashKey(context);
        DestinationState? winner = null;
        ulong bestScore = 0;

        foreach (var destination in availableDestinations)
        {
            var score = Score(hashKey, destination.DestinationId);
            if (score > bestScore)
            {
                bestScore = score;
                winner = destination;
            }
        }

        return winner;
    }

    private static string ResolveHashKey(HttpContext context)
    {
        if (context.Request.Headers.TryGetValue(HashHeader, out var header) &&
            !string.IsNullOrWhiteSpace(header))
        {
            return header.ToString();
        }

        return context.Connection.RemoteIpAddress?.ToString() ?? string.Empty;
    }

    private static ulong Score(string key, string destinationId)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes($"{key}|{destinationId}"));
        return BitConverter.ToUInt64(bytes, 0);
    }
}