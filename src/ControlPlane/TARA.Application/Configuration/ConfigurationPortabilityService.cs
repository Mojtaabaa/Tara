using System.Text.Json.Nodes;
using TARA.Application.Abstractions;
using TARA.Application.Routing;
using TARA.Application.Snapshots;
using TARA.Contracts.Configuration;
using TARA.Contracts.Routing;

namespace TARA.Application.Configuration;

public sealed class ConfigurationPortabilityService(
    IClusterStore store,
    IRouteStore routeStore,
    ClusterService clusters,
    Snapshots.EnvironmentRouteCatalog routeCatalog)
{
    public const int CurrentSchemaVersion = 2;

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

        var routes = await routeCatalog.GetRoutesAsync(environmentId, cancellationToken);
        return new EnvironmentConfigurationExport(CurrentSchemaVersion, routes, clusterList);
    }

    public async Task<IReadOnlyList<ClusterDto>> ImportAsync(
        Guid environmentId,
        ConfigurationImportRequest request,
        CancellationToken cancellationToken)
    {
        if (request.SchemaVersion is not (1 or 2))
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

        if (request.SchemaVersion >= 2 && request.Routes is not null)
        {
            await ImportRoutesAsync(environmentId, request, cancellationToken);
        }

        return await clusters.ListAsync(environmentId, cancellationToken);
    }

    private async Task ImportRoutesAsync(
        Guid environmentId,
        ConfigurationImportRequest request,
        CancellationToken cancellationToken)
    {
        var parsed = RouteImportParser.Parse(request.Routes!);
        var existingRoutes = await routeStore.ListAsync(environmentId, cancellationToken);
        var incomingRouteIds = parsed.Select(r => r.Id).ToHashSet(StringComparer.Ordinal);

        foreach (var route in parsed)
        {
            var errors = RouteValidation.ValidateCreate(route);
            if (errors.Count > 0)
            {
                throw new ClusterValidationException(errors);
            }

            var exists = existingRoutes.Any(r => r.Id == route.Id);
            if (exists)
            {
                await routeStore.UpdateAsync(
                    environmentId,
                    route.Id,
                    new UpdateRouteRequest(
                        route.ClusterId,
                        route.MatchPath,
                        route.MatchHosts,
                        route.Order,
                        route.PathRemovePrefix),
                    cancellationToken);
            }
            else
            {
                await routeStore.CreateAsync(environmentId, route, cancellationToken);
            }
        }

        if (request.ReplaceExisting)
        {
            foreach (var orphan in existingRoutes.Where(r => !incomingRouteIds.Contains(r.Id)))
            {
                await routeStore.DeleteAsync(environmentId, orphan.Id, cancellationToken);
            }
        }
    }
}