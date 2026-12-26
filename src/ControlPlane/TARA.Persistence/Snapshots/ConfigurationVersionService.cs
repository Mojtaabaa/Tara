using Microsoft.EntityFrameworkCore;
using TARA.Contracts.Snapshots;

namespace TARA.Persistence.Snapshots;

public sealed class ConfigurationVersionService(TaraDbContext db)
{
    public async Task<IReadOnlyList<ConfigurationVersionListItemDto>> ListAsync(
        Guid environmentId,
        CancellationToken cancellationToken)
    {
        await EnsureEnvironmentAsync(environmentId, cancellationToken);

        var active = await db.EnvironmentStates.AsNoTracking()
            .Where(s => s.EnvironmentId == environmentId)
            .Select(s => (int?)s.ActiveVersionNumber)
            .FirstOrDefaultAsync(cancellationToken);

        var rows = await db.ConfigurationVersions.AsNoTracking()
            .Where(v => v.EnvironmentId == environmentId)
            .OrderByDescending(v => v.VersionNumber)
            .Select(v => new { v.VersionNumber, v.CreatedUtc, v.Sha256 })
            .ToListAsync(cancellationToken);

        return rows.Select(r => new ConfigurationVersionListItemDto(
            r.VersionNumber,
            "Applied",
            r.CreatedUtc,
            r.Sha256,
            active.HasValue && r.VersionNumber == active.Value)).ToList();
    }

    public async Task<ConfigurationVersionDetailDto?> GetAsync(
        Guid environmentId,
        int version,
        CancellationToken cancellationToken)
    {
        await EnsureEnvironmentAsync(environmentId, cancellationToken);

        var row = await db.ConfigurationVersions.AsNoTracking()
            .FirstOrDefaultAsync(
                v => v.EnvironmentId == environmentId && v.VersionNumber == version,
                cancellationToken);

        return row is null
            ? null
            : new ConfigurationVersionDetailDto(row.VersionNumber, row.Sha256, row.CreatedUtc);
    }

    public async Task<ConfigurationVersionSummaryDto?> GetSummaryAsync(
        Guid environmentId,
        int version,
        CancellationToken cancellationToken)
    {
        await EnsureEnvironmentAsync(environmentId, cancellationToken);

        var row = await db.ConfigurationVersions.AsNoTracking()
            .FirstOrDefaultAsync(
                v => v.EnvironmentId == environmentId && v.VersionNumber == version,
                cancellationToken);

        if (row is null)
        {
            return null;
        }

        var parsed = VersionPayloadSummaryParser.Parse(row.PayloadJson);
        return new ConfigurationVersionSummaryDto(
            row.VersionNumber,
            row.Sha256,
            parsed.RouteIds,
            parsed.ClusterIds,
            parsed.DestinationCountsByCluster);
    }

    public async Task<ConfigurationVersionCompareDto?> CompareAsync(
        Guid environmentId,
        int leftVersion,
        int rightVersion,
        CancellationToken cancellationToken)
    {
        var left = await GetSummaryAsync(environmentId, leftVersion, cancellationToken);
        var right = await GetSummaryAsync(environmentId, rightVersion, cancellationToken);
        if (left is null || right is null)
        {
            return null;
        }

        var routesAdded = right.RouteIds.Except(left.RouteIds, StringComparer.Ordinal).ToList();
        var routesRemoved = left.RouteIds.Except(right.RouteIds, StringComparer.Ordinal).ToList();
        var clustersAdded = right.ClusterIds.Except(left.ClusterIds, StringComparer.Ordinal).ToList();
        var clustersRemoved = left.ClusterIds.Except(right.ClusterIds, StringComparer.Ordinal).ToList();

        var destChanges = new List<ClusterDestinationCountChangeDto>();
        foreach (var clusterId in left.ClusterIds.Union(right.ClusterIds, StringComparer.Ordinal).Order(StringComparer.Ordinal))
        {
            left.DestinationCountsByCluster.TryGetValue(clusterId, out var leftCount);
            right.DestinationCountsByCluster.TryGetValue(clusterId, out var rightCount);
            if (leftCount != rightCount)
            {
                destChanges.Add(new ClusterDestinationCountChangeDto(clusterId, leftCount, rightCount));
            }
        }

        return new ConfigurationVersionCompareDto(
            leftVersion,
            rightVersion,
            string.Equals(left.Sha256, right.Sha256, StringComparison.Ordinal),
            routesAdded,
            routesRemoved,
            clustersAdded,
            clustersRemoved,
            destChanges);
    }

    private async Task EnsureEnvironmentAsync(Guid environmentId, CancellationToken cancellationToken)
    {
        if (!await db.Environments.AnyAsync(e => e.Id == environmentId, cancellationToken))
        {
            throw new KeyNotFoundException($"Environment '{environmentId}' was not found.");
        }
    }
}