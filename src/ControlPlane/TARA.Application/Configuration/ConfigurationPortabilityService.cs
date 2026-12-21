using System.Text.Json.Nodes;
using TARA.Application.Abstractions;
using TARA.Application.Routing;
using TARA.Application.Snapshots;
using TARA.Contracts.Configuration;
using TARA.Contracts.Routing;

namespace TARA.Application.Configuration;

public sealed class ConfigurationPortabilityService(IClusterStore store, ClusterService clusters)
{
    public const int CurrentSchemaVersion = 1;

    public async Task<EnvironmentConfigurationExport> ExportAsync(Guid environmentId, CancellationToken cancellationToken)
    {
        if (!await store.EnvironmentExistsAsync(environmentId, cancellationToken))
        {
            throw new KeyNotFoundException($"Environment '{environmentId}' was not found.");
        }

        var dbClusters = await store.ListClustersAsync(environmentId, cancellationToken);
        var clusterList = dbClusters.Count > 0
            ? dbClusters
            : SandboxRouteTemplateProvider.LoadDevelopmentClustersFallback();

        var routes = SandboxRouteTemplateProvider.LoadDevelopmentRoutes();
        return new EnvironmentConfigurationExport(CurrentSchemaVersion, routes, clusterList);
    }

    public async Task<IReadOnlyList<ClusterDto>> ImportAsync(
        Guid environmentId,
        ConfigurationImportRequest request,
        CancellationToken cancellationToken)
    {
        if (request.SchemaVersion != CurrentSchemaVersion)
        {
            throw new ClusterValidationException([$"Unsupported schemaVersion '{request.SchemaVersion}'."]);
        }

        var errors = new List<string>();
        foreach (var cluster in request.Clusters)
        {
            errors.AddRange(ClusterValidation.ValidateCreate(cluster));
        }

        if (errors.Count > 0)
        {
            throw new ClusterValidationException(errors);
        }

        var existing = await clusters.ListAsync(environmentId, cancellationToken);
        var incomingIds = request.Clusters.Select(c => c.Id).ToHashSet(StringComparer.Ordinal);

        foreach (var cluster in request.Clusters)
        {
            var existingCluster = existing.FirstOrDefault(c => c.Id == cluster.Id);
            if (existingCluster is null)
            {
                await clusters.CreateAsync(
                    environmentId,
                    new CreateClusterRequest(
                        cluster.Id,
                        cluster.Policy,
                        cluster.Destinations,
                        cluster.SessionAffinityEnabled),
                    cancellationToken);
            }
            else
            {
                await clusters.UpdateAsync(
                    environmentId,
                    cluster.Id,
                    new UpdateClusterRequest(
                        cluster.Policy,
                        cluster.Destinations,
                        cluster.SessionAffinityEnabled),
                    cancellationToken);
            }
        }

        if (request.ReplaceExisting)
        {
            foreach (var orphan in existing.Where(c => !incomingIds.Contains(c.Id)))
            {
                try
                {
                    await clusters.DeleteAsync(environmentId, orphan.Id, cancellationToken);
                }
                catch (ClusterConflictException ex)
                {
                    throw new ClusterValidationException([ex.Message]);
                }
            }
        }

        return await clusters.ListAsync(environmentId, cancellationToken);
    }
}