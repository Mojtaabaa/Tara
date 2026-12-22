using TARA.Contracts.Routing;
using TARA.Domain.Routing;

// Discovery allowlist validation uses DiscoveryDestinationAllowlist when suffixes are supplied.

namespace TARA.Application.Routing;

public static class ClusterValidation
{
    private static readonly HashSet<string> AllowedPolicies = new(StringComparer.Ordinal)
    {
        "RoundRobin",
        "LeastRequests",
        "Random",
        "PowerOfTwoChoices",
        "FirstAlphabetical",
        "WeightedRoundRobin",
        "WeightedLeastRequests",
        "IpHash",
        "ConsistentHash",
        "EwmaLeastLatency",
        "AdaptiveWeighted",
        "ResourceAware",
    };

    public static IReadOnlyList<string> ValidateCreate(CreateClusterRequest request)
    {
        var errors = new List<string>();
        if (!RoutingIdentifiers.IsValidResourceId(request.Id))
        {
            errors.Add("Cluster id must match ^[A-Za-z0-9._-]{1,64}$.");
        }

        if (!AllowedPolicies.Contains(request.Policy))
        {
            errors.Add("Cluster policy is not supported.");
        }

        errors.AddRange(ValidateDestinations(request.Destinations));
        return errors;
    }

    public static IReadOnlyList<string> ValidateCreate(
        CreateClusterRequest request,
        IReadOnlyList<string> discoveryAllowedHostSuffixes)
    {
        var errors = ValidateCreate(request).ToList();
        errors.AddRange(ValidateDiscoveryAllowlist(request.Destinations, discoveryAllowedHostSuffixes));
        return errors;
    }

    public static IReadOnlyList<string> ValidateUpdate(UpdateClusterRequest request)
    {
        var errors = new List<string>();
        if (!AllowedPolicies.Contains(request.Policy))
        {
            errors.Add("Cluster policy is not supported.");
        }

        errors.AddRange(ValidateDestinations(request.Destinations));
        return errors;
    }

    private static IEnumerable<string> ValidateDestinations(IReadOnlyList<DestinationDto> destinations)
    {
        if (destinations.Count == 0)
        {
            yield return "At least one destination is required.";
            yield break;
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var destination in destinations)
        {
            if (!RoutingIdentifiers.IsValidResourceId(destination.Id))
            {
                yield return $"Destination id '{destination.Id}' is invalid.";
            }

            if (!seen.Add(destination.Id))
            {
                yield return $"Duplicate destination id '{destination.Id}'.";
            }

            if (destination.Weight is < 1 or > 100)
            {
                yield return $"Destination '{destination.Id}' weight must be between 1 and 100.";
            }

            if (!DestinationAddressRules.TryNormalize(destination.Address, out _, out var error))
            {
                yield return $"Destination '{destination.Id}': {error}";
            }
        }
    }

    private static IEnumerable<string> ValidateDiscoveryAllowlist(
        IReadOnlyList<DestinationDto> destinations,
        IReadOnlyList<string> allowedHostSuffixes)
    {
        if (allowedHostSuffixes.Count == 0)
        {
            yield break;
        }

        foreach (var destination in destinations)
        {
            if (!DestinationAddressRules.TryNormalize(destination.Address, out var uri, out _))
            {
                continue;
            }

            if (!DiscoveryDestinationAllowlist.IsHostAllowed(uri!, allowedHostSuffixes))
            {
                yield return $"Destination '{destination.Id}' address is outside discovery allowlist.";
            }
        }
    }
}