using TARA.Contracts.Health;

namespace TARA.Persistence.Health;

public static class EnvironmentRuntimeHealthAggregator
{
    private static readonly string[] StatusPrecedence =
    [
        RuntimeHealthStatuses.Healthy,
        RuntimeHealthStatuses.Unknown,
        RuntimeHealthStatuses.Degraded,
        RuntimeHealthStatuses.Unhealthy,
    ];

    public static string MergeNodeAndDestinationStatus(
        string nodeAggregateStatus,
        IReadOnlyList<DestinationHealthItemDto> destinations)
    {
        var destinationStatus = ResolveDestinationAggregateStatus(destinations);
        return PickWorstStatus(nodeAggregateStatus, destinationStatus);
    }

    public static string ResolveDestinationAggregateStatus(IReadOnlyList<DestinationHealthItemDto> destinations)
    {
        if (destinations.Count == 0)
        {
            return RuntimeHealthStatuses.Unknown;
        }

        var routable = destinations
            .Where(d => d.Status is not DestinationRuntimeStatuses.Disabled
                and not DestinationRuntimeStatuses.Draining)
            .ToList();

        if (routable.Count == 0)
        {
            return RuntimeHealthStatuses.Unknown;
        }

        var unhealthyCount = routable.Count(d =>
            d.Status is DestinationRuntimeStatuses.Unhealthy
                or DestinationRuntimeStatuses.CircuitOpen
                or DestinationRuntimeStatuses.OutlierEjected);
        if (unhealthyCount == routable.Count)
        {
            return RuntimeHealthStatuses.Unhealthy;
        }

        if (unhealthyCount > 0)
        {
            return RuntimeHealthStatuses.Degraded;
        }

        var unknownCount = routable.Count(d => d.Status == DestinationRuntimeStatuses.Unknown);
        if (unknownCount == routable.Count)
        {
            return RuntimeHealthStatuses.Unknown;
        }

        if (unknownCount > 0)
        {
            return RuntimeHealthStatuses.Degraded;
        }

        return RuntimeHealthStatuses.Healthy;
    }

    public static string PickWorstStatus(string first, string second)
    {
        var firstRank = Array.IndexOf(StatusPrecedence, first);
        var secondRank = Array.IndexOf(StatusPrecedence, second);
        if (firstRank < 0)
        {
            firstRank = 1;
        }

        if (secondRank < 0)
        {
            secondRank = 1;
        }

        return firstRank >= secondRank ? first : second;
    }
}