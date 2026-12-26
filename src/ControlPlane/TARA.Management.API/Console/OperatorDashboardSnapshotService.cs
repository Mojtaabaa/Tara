using System.Net.Http.Json;
using TARA.Application.Console;
using TARA.Contracts.Health;
using TARA.Contracts.Nodes;
using TARA.Contracts.Release;
using TARA.Persistence.Health;
using TARA.Persistence.Nodes;
using TARA.Persistence.Operations;

namespace TARA.Management.API.Console;

public sealed class OperatorDashboardSnapshotService(
    ProxyNodeSyncService nodes,
    EnvironmentRuntimeHealthService health,
    MaintenanceService maintenance,
    IConfiguration configuration,
    IHttpClientFactory httpClientFactory)
{
    public async Task<OperatorDashboardSnapshot> BuildAsync(Guid environmentId, CancellationToken cancellationToken)
    {
        IReadOnlyList<NodeListItem> nodeRows;
        try
        {
            nodeRows = await nodes.ListAsync(environmentId, cancellationToken);
        }
        catch (KeyNotFoundException)
        {
            throw;
        }

        var healthSummary = await health.GetSummaryAsync(environmentId, cancellationToken);
        var maintenanceStatus = await maintenance.GetStatusAsync(environmentId, cancellationToken);
        var analytics = await TryFetchAnalyticsAsync(cancellationToken);

        var nodesOnline = nodeRows.Count(n =>
            n.State is NodePresenceStates.Online or NodePresenceStates.Degraded);
        var destinations = healthSummary.Destinations;
        var healthyDest = destinations.Count(d =>
            string.Equals(d.Status, DestinationRuntimeStatuses.Healthy, StringComparison.Ordinal));

        return new OperatorDashboardSnapshot
        {
            EnvironmentId = environmentId,
            NodeCount = nodeRows.Count,
            NodesOnline = nodesOnline,
            DestinationsHealthy = healthyDest,
            DestinationsTotal = destinations.Count,
            RuntimeStale = healthSummary.Stale,
            InMaintenance = maintenanceStatus.InMaintenance,
            AvailabilityPercent = analytics?.AvailabilityPercent,
            LatencyP95Ms = analytics?.LatencyP95Ms,
            AnalyticsUnavailable = analytics is null,
        };
    }

    private async Task<AnalyticsSummaryDto?> TryFetchAnalyticsAsync(CancellationToken cancellationToken)
    {
        var baseUri = configuration["Tara:Analytics:ProxyBaseUri"];
        if (string.IsNullOrWhiteSpace(baseUri))
        {
            return null;
        }

        try
        {
            var client = httpClientFactory.CreateClient();
            var uri = new Uri(new Uri(baseUri.TrimEnd('/') + "/"), "ops/analytics/summary");
            return await client.GetFromJsonAsync<AnalyticsSummaryDto>(uri, cancellationToken);
        }
        catch (HttpRequestException)
        {
            return null;
        }
    }
}