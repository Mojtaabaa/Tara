using System.Text.Json;
using System.Text.Json.Nodes;
using TARA.Application.Abstractions;
using TARA.Common.Snapshots;
using TARA.Application.Snapshots;
using TARA.Contracts.Release;
using TARA.Contracts.Snapshots;
using Microsoft.EntityFrameworkCore;
using TARA.Persistence.Release;

namespace TARA.Persistence.Snapshots;

public sealed class SnapshotPublishPlanner(
    IClusterStore clusterStore,
    EnvironmentRouteCatalog routeCatalog,
    TaraDbContext db,
    ReleaseAdminService releases)
{
    public async Task<PublishPlanDto> PlanAsync(Guid environmentId, CancellationToken cancellationToken = default)
    {
        if (!await clusterStore.EnvironmentExistsAsync(environmentId, cancellationToken))
        {
            return new PublishPlanDto(0, string.Empty, [$"Environment '{environmentId}' was not found."]);
        }

        try
        {
            var (sha256, nextVersion, _) = await CompilePreviewAsync(environmentId, cancellationToken);
            return new PublishPlanDto(nextVersion, sha256, []);
        }
        catch (SnapshotValidationException ex)
        {
            return new PublishPlanDto(0, string.Empty, ex.Errors);
        }
        catch (Exception ex)
        {
            return new PublishPlanDto(0, string.Empty, [ex.Message]);
        }
    }

    public async Task<IReadOnlyList<string>> ValidateAsync(Guid environmentId, CancellationToken cancellationToken = default)
    {
        var plan = await PlanAsync(environmentId, cancellationToken);
        return plan.ValidationErrors;
    }

    private async Task<(string Sha256, int NextVersion, JsonElement ReverseProxy)> CompilePreviewAsync(
        Guid environmentId,
        CancellationToken cancellationToken)
    {
        var clusters = await clusterStore.ListClustersAsync(environmentId, cancellationToken);

        if (clusters.Count == 0)
        {
            throw new SnapshotValidationException(["No clusters available to publish."]);
        }

        var routes = await routeCatalog.GetRoutesAsync(environmentId, cancellationToken);
        var releasePolicies = await releases.ListForCompileAsync(environmentId, cancellationToken);
        clusters = CanaryClusterMerger.Apply(clusters, routes, releasePolicies);

        var reverseProxy = YarpSnapshotCompiler.CompileReverseProxy(routes, clusters);
        await ValidateLinkHostConflictsAsync(environmentId, cancellationToken);
        var reverseProxyElement = JsonSerializer.SerializeToElement(reverseProxy);
        var canonical = SnapshotIntegrity.CanonicalUtf8(reverseProxyElement);
        var sha256 = SnapshotIntegrity.ComputeSha256Hex(canonical);

        var nextVersion = await db.ConfigurationVersions
            .Where(v => v.EnvironmentId == environmentId)
            .Select(v => (int?)v.VersionNumber)
            .MaxAsync(cancellationToken) ?? 0;
        nextVersion += 1;

        return (sha256, nextVersion, reverseProxyElement);
    }

    private async Task ValidateLinkHostConflictsAsync(Guid environmentId, CancellationToken cancellationToken)
    {
        var linkHosts = await db.LinkDomains.AsNoTracking()
            .Where(d => d.EnvironmentId == environmentId && d.DeletedUtc == null)
            .Select(d => d.Host)
            .ToListAsync(cancellationToken);
        if (linkHosts.Count == 0)
            return;

        var routeHosts = await db.Routes.AsNoTracking()
            .Where(r => r.EnvironmentId == environmentId && r.MatchHostsJson != null)
            .Select(r => new { r.RouteId, r.MatchHostsJson })
            .ToListAsync(cancellationToken);
        var errors = new List<string>();
        foreach (var route in routeHosts)
        {
            if (string.IsNullOrWhiteSpace(route.MatchHostsJson))
                continue;
            List<string>? hosts;
            try
            {
                hosts = JsonSerializer.Deserialize<List<string>>(route.MatchHostsJson);
            }
            catch (JsonException)
            {
                continue;
            }

            if (hosts is null) continue;
            foreach (var host in hosts)
            {
                var normalized = host.Trim().TrimStart('*', '.').ToLowerInvariant();
                foreach (var linkHost in linkHosts)
                {
                    if (string.Equals(normalized, linkHost, StringComparison.OrdinalIgnoreCase))
                    {
                        errors.Add($"Link domain '{linkHost}' conflicts with route '{route.RouteId}' host.");
                    }
                }
            }
        }

        if (errors.Count > 0)
            throw new SnapshotValidationException(errors);
    }
}