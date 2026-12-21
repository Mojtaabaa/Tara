using TARA.Contracts.Routing;

namespace TARA.Application.Abstractions;

public interface IClusterStore
{
    Task<bool> EnvironmentExistsAsync(Guid environmentId, CancellationToken cancellationToken);
    Task<IReadOnlyList<ClusterDto>> ListClustersAsync(Guid environmentId, CancellationToken cancellationToken);
    Task<ClusterDto?> GetClusterAsync(Guid environmentId, string clusterId, CancellationToken cancellationToken);
    Task<ClusterDto> CreateClusterAsync(Guid environmentId, CreateClusterRequest request, CancellationToken cancellationToken);
    Task<ClusterDto> UpdateClusterAsync(Guid environmentId, string clusterId, UpdateClusterRequest request, CancellationToken cancellationToken);
    Task DeleteClusterAsync(Guid environmentId, string clusterId, CancellationToken cancellationToken);
    Task<bool> HasRouteReferenceAsync(Guid environmentId, string clusterId, CancellationToken cancellationToken);
}