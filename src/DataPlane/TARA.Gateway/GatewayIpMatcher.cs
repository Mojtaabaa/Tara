using System.Net;

namespace TARA.Gateway;

public static class GatewayIpMatcher
{
    public static bool IsMatch(IPAddress address, string cidr)
    {
        var parts = cidr.Split('/', 2, StringSplitOptions.TrimEntries);
        if (!IPAddress.TryParse(parts[0], out var network))
        {
            return false;
        }

        if (parts.Length == 1)
        {
            return address.Equals(network);
        }

        if (!int.TryParse(parts[1], out var prefixLength))
        {
            return false;
        }

        var networkBytes = network.GetAddressBytes();
        var addressBytes = address.GetAddressBytes();
        if (networkBytes.Length != addressBytes.Length)
        {
            return false;
        }

        var fullBytes = prefixLength / 8;
        var remainingBits = prefixLength % 8;
        for (var i = 0; i < fullBytes; i++)
        {
            if (networkBytes[i] != addressBytes[i])
            {
                return false;
            }
        }

        if (remainingBits == 0)
        {
            return true;
        }

        var mask = (byte)~(0xFF >> remainingBits);
        return (networkBytes[fullBytes] & mask) == (addressBytes[fullBytes] & mask);
    }

    public static bool IsAllowed(IPAddress client, string[] allowed, string[] denied)
    {
        foreach (var deny in denied)
        {
            if (IsMatch(client, deny))
            {
                return false;
            }
        }

        if (allowed.Length == 0)
        {
            return true;
        }

        return allowed.Any(allow => IsMatch(client, allow));
    }
}