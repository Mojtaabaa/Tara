namespace TARA.Domain.Routing;

public static class DiscoveryDestinationAllowlist
{
    public static bool IsHostAllowed(Uri normalizedUri, IReadOnlyList<string> allowedHostSuffixes)
    {
        if (allowedHostSuffixes.Count == 0)
        {
            return true;
        }

        var host = normalizedUri.Host;
        foreach (var entry in allowedHostSuffixes)
        {
            var suffix = entry?.Trim();
            if (string.IsNullOrWhiteSpace(suffix))
            {
                continue;
            }

            if (string.Equals(host, suffix, StringComparison.OrdinalIgnoreCase) ||
                host.EndsWith('.' + suffix.TrimStart('.'), StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}