using Microsoft.EntityFrameworkCore;
using TARA.Application.Abstractions;
using TARA.Contracts.Health;
using TARA.Contracts.Nodes;
using TARA.Persistence.Entities;
using TARA.Persistence.Nodes;

namespace TARA.Persistence.Health;

public sealed class EnvironmentRuntimeHealthService(
    TaraDbContext db,
    IClusterStore clusterStore,
    IAppCache? cache = null)
{
    private static readonly TimeSpan OnlineWindow = TimeSpan.FromSeconds(90);

    public async Task<EnvironmentHealthSummaryDto> GetSummaryAsync(
        Guid environmentId,
        CancellationToken cancellationToken = default)
    {
        if (cache is not { Enabled: true })
            return await LoadSummaryAsync(environmentId, cancellationToken);

        var cached = await cache.GetOrCreateAsync<EnvironmentHealthSummaryDto>(
            $"health:env:{environmentId:N}:summary",
            token => LoadSummaryAsync(environmentId, token),
            new CacheEntryOptions
            {
                // Health is high-velocity: short TTL bounds staleness even if an invalidation signal is missed.
                AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(3),
                Tags = [CacheTags.EnvironmentHealth(environmentId)],
            },
            cancellationToken);

        return cached ?? await LoadSummaryAsync(environmentId, cancellationToken);
    }

    private async Task<EnvironmentHealthSummaryDto> LoadSummaryAsync(
        Guid environmentId,
        CancellationToken cancellationToken)
    {
        if (!await db.Environments.AnyAsync(e => e.Id == environmentId, cancellationToken))
        {
            throw new KeyNotFoundException($"Environment '{environmentId}' was not found.");
        }

        var nodes = await db.ProxyNodes
            .AsNoTracking()
            .Where(n => n.EnvironmentId == environmentId && n.Enabled)
            .ToListAsync(cancellationToken);

        var state = await db.EnvironmentStates.AsNoTracking()
            .FirstOrDefaultAsync(s => s.EnvironmentId == environmentId, cancellationToken);
        var activeVersion = state?.ActiveVersionNumber ?? 0;

        var nodeIds = nodes.Select(n => n.Id).ToList();
        var ackRows = nodeIds.Count == 0
            ? []
            : await db.NodeConfigurationStates.AsNoTracking()
                .Where(r => nodeIds.Contains(r.NodeId) && r.VersionNumber == activeVersion)
                .ToListAsync(cancellationToken);

        var onlineCount = 0;
        var stale = false;

        foreach (var node in nodes)
        {
            var presence = ResolvePresence(node);
            if (presence is NodePresenceStates.Online or NodePresenceStates.Degraded)
            {
                onlineCount++;
            }

            if (presence is NodePresenceStates.Online or NodePresenceStates.Degraded && activeVersion > 0)
            {
                if (node.ReportedAppliedVersion < activeVersion)
                {
                    stale = true;
                }

                var ack = ackRows.FirstOrDefault(r => r.NodeId == node.Id);
                if (ack is null || ack.State != NodeAckStates.Applied)
                {
                    stale = true;
                }
            }
        }

        if (nodes.Count > 0 && onlineCount == 0)
        {
            stale = true;
        }

        var nodeStatus = ResolveNodeAggregateStatus(nodes.Count, onlineCount, stale);
        var onlineNodeIds = nodes
            .Where(n =>
            {
                var presence = ResolvePresence(n);
                return presence is NodePresenceStates.Online or NodePresenceStates.Degraded;
            })
            .Select(n => n.Id)
            .ToHashSet();
        var destinations = await BuildDestinationInventoryAsync(
            environmentId,
            onlineNodeIds,
            cancellationToken);

        var status = destinations.Count == 0
            ? nodeStatus
            : EnvironmentRuntimeHealthAggregator.MergeNodeAndDestinationStatus(nodeStatus, destinations);

        return new EnvironmentHealthSummaryDto(
            status,
            stale,
            DateTime.UtcNow,
            destinations);
    }

    private static string ResolveNodeAggregateStatus(int nodeCount, int onlineCount, bool stale)
    {
        if (nodeCount == 0)
        {
            return RuntimeHealthStatuses.Unknown;
        }

        if (onlineCount == 0)
        {
            return RuntimeHealthStatuses.Unhealthy;
        }

        if (stale || onlineCount < nodeCount)
        {
            return RuntimeHealthStatuses.Degraded;
        }

        return RuntimeHealthStatuses.Healthy;
    }

    private static string ResolvePresence(ProxyNodeRecord node)
    {
        if (node.LastSeenUtc is null)
        {
            return NodePresenceStates.Offline;
        }

        var age = DateTime.UtcNow - node.LastSeenUtc.Value;
        if (age > OnlineWindow)
        {
            return NodePresenceStates.Offline;
        }

        return node.ReportedState is NodePresenceStates.Degraded or NodePresenceStates.Online
            ? node.ReportedState
            : NodePresenceStates.Online;
    }

    private async Task<IReadOnlyList<DestinationHealthItemDto>> BuildDestinationInventoryAsync(
        Guid environmentId,
        IReadOnlySet<Guid> onlineNodeIds,
        CancellationToken cancellationToken)
    {
        var clusters = await clusterStore.ListClustersAsync(environmentId, cancellationToken);
        if (clusters.Count == 0)
        {
            return [];
        }

        var probeCutoff = DateTime.UtcNow - OnlineWindow;
        var probeReports = onlineNodeIds.Count == 0
            ? []
            : await db.NodeDestinationHealthRecords.AsNoTracking()
                .Where(r => onlineNodeIds.Contains(r.NodeId) && r.ObservedUtc >= probeCutoff)
                .ToListAsync(cancellationToken);

        var latestProbeByKey = probeReports
            .GroupBy(r => DestinationProbeKey(r.ClusterId, r.DestinationId))
            .ToDictionary(
                g => g.Key,
                g => g.OrderByDescending(x => x.ObservedUtc).First());

        var items = new List<DestinationHealthItemDto>();
        foreach (var cluster in clusters.OrderBy(c => c.Id, StringComparer.Ordinal))
        {
            foreach (var destination in cluster.Destinations.OrderBy(d => d.Id, StringComparer.Ordinal))
            {
                var status = DestinationRuntimeStatuses.Unknown;
                if (!destination.Enabled)
                {
                    status = DestinationRuntimeStatuses.Disabled;
                }
                else if (destination.Draining)
                {
                    status = DestinationRuntimeStatuses.Draining;
                }
                else if (latestProbeByKey.TryGetValue(DestinationProbeKey(cluster.Id, destination.Id), out var report))
                {
                    status = NormalizeReportedDestinationStatus(report.Status);
                }

                items.Add(new DestinationHealthItemDto(cluster.Id, destination.Id, status));
            }
        }

        return items;
    }

    private static string DestinationProbeKey(string clusterId, string destinationId) =>
        $"{clusterId}\u001f{destinationId}";

    private static string NormalizeReportedDestinationStatus(string status) =>
        status switch
        {
            DestinationRuntimeStatuses.Healthy => DestinationRuntimeStatuses.Healthy,
            DestinationRuntimeStatuses.Unhealthy => DestinationRuntimeStatuses.Unhealthy,
            DestinationRuntimeStatuses.CircuitOpen => DestinationRuntimeStatuses.CircuitOpen,
            DestinationRuntimeStatuses.OutlierEjected => DestinationRuntimeStatuses.OutlierEjected,
            DestinationRuntimeStatuses.Unknown => DestinationRuntimeStatuses.Unknown,
            _ => DestinationRuntimeStatuses.Unknown,
        };
}