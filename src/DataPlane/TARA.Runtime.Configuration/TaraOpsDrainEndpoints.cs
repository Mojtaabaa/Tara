using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace TARA.Runtime.Configuration;

public static class TaraOpsDrainEndpoints
{
    public static IEndpointRouteBuilder MapTaraOpsDrain(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/ops/drain", (HttpContext context, TaraGracefulDrainState drainState) =>
        {
            var remote = context.Connection.RemoteIpAddress;
            if (remote is null || !IPAddress.IsLoopback(remote))
            {
                return Results.StatusCode(StatusCodes.Status403Forbidden);
            }

            drainState.BeginDrain();
            return Results.NoContent();
        });

        return endpoints;
    }
}