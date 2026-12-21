using TARA.Application.Abstractions;
using TARA.Contracts.Routing;

namespace TARA.Application.Routing;

public sealed class ClusterService(IClusterStore store)
{
    public async Task<IReadOnlyList<ClusterDto>> ListAsync(Guid environmentId, CancellationToken cancellationToken)
    {
        await EnsureEnvironmentAsync(environmentId, cancellationToken);
        return await store.ListClustersAsync(environmentId, cancellationToken);
    }

    public async Task<ClusterDto> GetAsync(Guid environmentId, string clusterId, CancellationToken cancellationToken)
    {
        await EnsureEnvironmentAsync(environmentId, cancellationToken);
        var cluster = await store.GetClusterAsync(environmentId, clusterId, cancellationToken);
        return cluster ?? throw new KeyNotFoundException($"Cluster '{clusterId}' was not found.");
    }

    public async Task<ClusterDto> CreateAsync(Guid environmentId, CreateClusterRequest request, CancellationToken cancellationToken)
    {
        await EnsureEnvironmentAsync(environmentId, cancellationToken);
        var errors = ClusterValidation.ValidateCreate(request);
        if (errors.Count > 0)
        {
            throw new ClusterValidationException(errors);
        }

        return await store.CreateClusterAsync(environmentId, request, cancellationToken);
    }

    public async Task<ClusterDto> UpdateAsync(
        Guid environmentId,
        string clusterId,
        UpdateClusterRequest request,
        CancellationToken cancellationToken)
    {
        await EnsureEnvironmentAsync(environmentId, cancellationToken);
        var errors = ClusterValidation.ValidateUpdate(request);
        if (errors.Count > 0)
        {
            throw new ClusterValidationException(errors);
        }

        return await store.UpdateClusterAsync(environmentId, clusterId, request, cancellationToken);
    }

    public async Task DeleteAsync(Guid environmentId, string clusterId, CancellationToken cancellationToken)
    {
        await EnsureEnvironmentAsync(environmentId, cancellationToken);

        if (await store.HasRouteReferenceAsync(environmentId, clusterId, cancellationToken))
        {
            throw new ClusterConflictException($"Cluster '{clusterId}' is referenced by one or more routes.");
        }

        await store.DeleteClusterAsync(environmentId, clusterId, cancellationToken);
    }

    private async Task EnsureEnvironmentAsync(Guid environmentId, CancellationToken cancellationToken)
    {
        if (!await store.EnvironmentExistsAsync(environmentId, cancellationToken))
        {
            throw new KeyNotFoundException($"Environment '{environmentId}' was not found.");
        }
    }
}