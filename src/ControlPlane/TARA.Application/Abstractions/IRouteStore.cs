using TARA.Contracts.Routing;

namespace TARA.Application.Abstractions;

public interface IRouteStore
{
    Task<bool> EnvironmentExistsAsync(Guid environmentId, CancellationToken cancellationToken);

    Task<IReadOnlyList<RouteDto>> ListAsync(Guid environmentId, CancellationToken cancellationToken);

    Task<RouteDto> GetAsync(Guid environmentId, string routeId, CancellationToken cancellationToken);

    Task<RouteDto> CreateAsync(Guid environmentId, CreateRouteRequest request, CancellationToken cancellationToken);

    Task<RouteDto> UpdateAsync(Guid environmentId, string routeId, UpdateRouteRequest request, CancellationToken cancellationToken);

    Task DeleteAsync(Guid environmentId, string routeId, CancellationToken cancellationToken);
}