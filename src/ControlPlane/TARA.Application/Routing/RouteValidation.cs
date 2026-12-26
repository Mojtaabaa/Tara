using TARA.Contracts.Routing;

namespace TARA.Application.Routing;

public static class RouteValidation
{
    public static IReadOnlyList<string> ValidateCreate(CreateRouteRequest request)
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(request.Id))
        {
            errors.Add("Route id is required.");
        }
        else if (request.Id.Length > 64)
        {
            errors.Add("Route id must be at most 64 characters.");
        }

        if (string.IsNullOrWhiteSpace(request.ClusterId))
        {
            errors.Add("ClusterId is required.");
        }

        if (string.IsNullOrWhiteSpace(request.MatchPath))
        {
            errors.Add("Match path is required.");
        }
        else if (request.MatchPath.Length > 512)
        {
            errors.Add("Match path must be at most 512 characters.");
        }

        if (request.Order < 0 || request.Order > 10000)
        {
            errors.Add("Order must be between 0 and 10000.");
        }

        return errors;
    }

    public static IReadOnlyList<string> ValidateUpdate(UpdateRouteRequest request) =>
        ValidateCreate(new CreateRouteRequest("x", request.ClusterId, request.MatchPath, request.MatchHosts, request.Order, request.PathRemovePrefix))
            .Where(e => !e.StartsWith("Route id", StringComparison.Ordinal))
            .ToList();
}