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
        var dbClusters = await clusterStore.ListClustersAsync(environmentId, cancellationToken);
        var clusters = dbClusters.Count > 0
            ? dbClusters
            : SandboxRouteTemplateProvider.LoadDevelopmentClustersFallback();

        if (clusters.Count == 0)
        {
            throw new SnapshotValidationException(["No clusters available to publish."]);
        }

        var routes = SandboxRouteTemplateProvider.LoadDevelopmentRoutes();
        var releasePolicies = await releases.ListForCompileAsync(environmentId, cancellationToken);
        clusters = CanaryClusterMerger.Apply(clusters, routes, releasePolicies);

        var reverseProxy = YarpSnapshotCompiler.CompileReverseProxy(routes, clusters);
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
}