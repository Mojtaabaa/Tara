using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Http;
using Yarp.ReverseProxy.LoadBalancing;
using Yarp.ReverseProxy.Model;

namespace TARA.Balancing;

/// <summary>Sticky routing by client IP (SRS P2-07).</summary>
public sealed class IpHashLoadBalancingPolicy : ILoadBalancingPolicy
{
    public string Name => "IpHash";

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

        var clientIp = context.Connection.RemoteIpAddress?.ToString() ?? string.Empty;
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(clientIp));
        var index = BitConverter.ToUInt32(hash, 0) % (uint)availableDestinations.Count;
        return availableDestinations[(int)index];
    }
}