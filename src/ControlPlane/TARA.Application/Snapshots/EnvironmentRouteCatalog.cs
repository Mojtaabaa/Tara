using System.Text.Json.Nodes;
using TARA.Application.Abstractions;

namespace TARA.Application.Snapshots;

public sealed class EnvironmentRouteCatalog(IRouteStore routes)
{
    public async Task<JsonObject> GetRoutesAsync(Guid environmentId, CancellationToken cancellationToken = default)
    {
        var list = await routes.ListAsync(environmentId, cancellationToken);
        if (list.Count == 0)
        {
            // Publish/validate uses only DB routes; sandbox appsettings templates are for local dev proxies, not production control plane.
            return new JsonObject();
        }

        return YarpRouteCompiler.ToJsonObject(list);
    }
}