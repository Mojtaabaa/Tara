using TARA.Application.Abstractions;
using TARA.Contracts.Routing;

namespace TARA.Application.Routing;

public sealed class RouteService(IRouteStore store)
{
    public Task<IReadOnlyList<RouteDto>> ListAsync(Guid environmentId, CancellationToken cancellationToken) =>
        store.ListAsync(environmentId, cancellationToken);

    public Task<RouteDto> GetAsync(Guid environmentId, string routeId, CancellationToken cancellationToken) =>
        store.GetAsync(environmentId, routeId, cancellationToken);

    public async Task<RouteDto> CreateAsync(
        Guid environmentId,
        CreateRouteRequest request,
        CancellationToken cancellationToken)
    {
        var errors = RouteValidation.ValidateCreate(request);
        if (errors.Count > 0)
        {
            throw new RouteValidationException(errors);
        }

        if (!await store.EnvironmentExistsAsync(environmentId, cancellationToken))
        {
            throw new KeyNotFoundException($"Environment '{environmentId}' was not found.");
        }

        return await store.CreateAsync(environmentId, request, cancellationToken);
    }

    public async Task<RouteDto> UpdateAsync(
        Guid environmentId,
        string routeId,
        UpdateRouteRequest request,
        CancellationToken cancellationToken)
    {
        var errors = RouteValidation.ValidateUpdate(request);
        if (errors.Count > 0)
        {
            throw new RouteValidationException(errors);
        }

        return await store.UpdateAsync(environmentId, routeId, request, cancellationToken);
    }

    public Task DeleteAsync(Guid environmentId, string routeId, CancellationToken cancellationToken) =>
        store.DeleteAsync(environmentId, routeId, cancellationToken);
}

public sealed class RouteValidationException(IReadOnlyList<string> errors) : Exception("Route validation failed.")
{
    public IReadOnlyList<string> Errors { get; } = errors;
}