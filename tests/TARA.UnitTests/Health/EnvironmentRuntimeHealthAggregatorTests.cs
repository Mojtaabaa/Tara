using TARA.Contracts.Health;
using TARA.Persistence.Health;

namespace TARA.UnitTests.Health;

public class EnvironmentRuntimeHealthAggregatorTests
{
    [Fact]
    public void ResolveDestinationAggregate_all_unhealthy_returns_unhealthy()
    {
        var items = new[]
        {
            new DestinationHealthItemDto("c1", "d1", DestinationRuntimeStatuses.Unhealthy),
            new DestinationHealthItemDto("c1", "d2", DestinationRuntimeStatuses.Unhealthy),
        };

        var status = EnvironmentRuntimeHealthAggregator.ResolveDestinationAggregateStatus(items);
        Assert.Equal(RuntimeHealthStatuses.Unhealthy, status);
    }

    [Fact]
    public void ResolveDestinationAggregate_circuit_open_counts_as_unhealthy()
    {
        var items = new[]
        {
            new DestinationHealthItemDto("c1", "d1", DestinationRuntimeStatuses.Healthy),
            new DestinationHealthItemDto("c1", "d2", DestinationRuntimeStatuses.CircuitOpen),
        };

        var status = EnvironmentRuntimeHealthAggregator.ResolveDestinationAggregateStatus(items);
        Assert.Equal(RuntimeHealthStatuses.Degraded, status);
    }

    [Fact]
    public void ResolveDestinationAggregate_partial_unhealthy_returns_degraded()
    {
        var items = new[]
        {
            new DestinationHealthItemDto("c1", "d1", DestinationRuntimeStatuses.Healthy),
            new DestinationHealthItemDto("c1", "d2", DestinationRuntimeStatuses.Unhealthy),
        };

        var status = EnvironmentRuntimeHealthAggregator.ResolveDestinationAggregateStatus(items);
        Assert.Equal(RuntimeHealthStatuses.Degraded, status);
    }

    [Fact]
    public void Merge_node_healthy_destinations_unhealthy_returns_unhealthy()
    {
        var merged = EnvironmentRuntimeHealthAggregator.MergeNodeAndDestinationStatus(
            RuntimeHealthStatuses.Healthy,
            [new DestinationHealthItemDto("c1", "d1", DestinationRuntimeStatuses.Unhealthy)]);

        Assert.Equal(RuntimeHealthStatuses.Unhealthy, merged);
    }
}