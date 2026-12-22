using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
namespace TARA.Persistence.Snapshots;

public sealed class GatewaySnapshotCompiler(TaraDbContext db, IConfiguration configuration)
{
    public async Task<JsonObject> CompileAsync(Guid environmentId, CancellationToken cancellationToken = default)
    {
        var salt = configuration["Tara:Gateway:ApiKeySalt"] ?? "change-me-gateway-api-key-salt";

        var tenants = await db.Tenants.AsNoTracking()
            .Where(t => t.EnvironmentId == environmentId && t.Enabled)
            .OrderBy(t => t.ExternalKey)
            .Select(t => new { t.ExternalKey })
            .ToListAsync(cancellationToken);

        var security = await db.SecurityPolicies.AsNoTracking()
            .Where(p => p.EnvironmentId == environmentId)
            .ToListAsync(cancellationToken);

        var traffic = await db.TrafficPolicies.AsNoTracking()
            .Where(p => p.EnvironmentId == environmentId)
            .ToListAsync(cancellationToken);

        var keys = await db.GatewayApiKeys.AsNoTracking()
            .Where(k => k.EnvironmentId == environmentId && k.RevokedUtc == null)
            .Include(k => k.Tenant)
            .ToListAsync(cancellationToken);

        var routes = new JsonObject();

        foreach (var policy in security)
        {
            var routeKey = policy.RouteId ?? "*";
            var routeNode = EnsureRoute(routes, routeKey);
            routeNode["Security"] = JsonNode.Parse(policy.PolicyJson);
        }

        foreach (var policy in traffic)
        {
            var routeKey = policy.RouteId ?? "*";
            var routeNode = EnsureRoute(routes, routeKey);
            var trafficNode = JsonNode.Parse(policy.PolicyJson)!.AsObject();
            if (policy.TenantId is not null && policy.Tenant?.ExternalKey is not null)
            {
                trafficNode["TenantExternalKey"] = policy.Tenant.ExternalKey;
            }

            routeNode["Traffic"] = trafficNode;
        }

        var revokedJwts = await db.RevokedJwts.AsNoTracking()
            .Where(j => j.EnvironmentId == environmentId)
            .Select(j => j.JwtId)
            .ToListAsync(cancellationToken);

        var keyArray = new JsonArray();
        foreach (var key in keys.OrderBy(k => k.Prefix))
        {
            keyArray.Add(new JsonObject
            {
                ["KeyHash"] = key.KeyHash,
                ["Prefix"] = key.Prefix,
                ["TenantExternalKey"] = key.Tenant?.ExternalKey,
            });
        }

        return new JsonObject
        {
            ["Routes"] = routes,
            ["Tenants"] = JsonSerializer.SerializeToNode(tenants),
            ["ApiKeySalt"] = salt,
            ["ApiKeys"] = keyArray,
            ["Jwt"] = new JsonObject
            {
                ["Issuer"] = configuration["Tara:Gateway:Jwt:Issuer"] ?? configuration["Tara:Jwt:Issuer"] ?? "TARA",
                ["Audience"] = configuration["Tara:Gateway:Jwt:Audience"] ?? "TARA.Gateway",
            },
            ["RevokedJwtIds"] = JsonSerializer.SerializeToNode(revokedJwts),
        };
    }

    private static JsonObject EnsureRoute(JsonObject routes, string routeKey)
    {
        if (routes[routeKey] is JsonObject existing)
        {
            return existing;
        }

        var created = new JsonObject();
        routes[routeKey] = created;
        return created;
    }
}