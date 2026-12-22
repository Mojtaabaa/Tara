using TARA.Contracts.Gateway;

namespace TARA.Gateway;

public static class GatewayTrafficResolver
{
    public static GatewayRouteTrafficSpec? Resolve(GatewayRoutePolicy? policy, string? tenantExternalKey)
    {
        if (policy is null)
        {
            return null;
        }

        if (policy.TrafficRules is { Count: > 0 } rules)
        {
            var tenant = tenantExternalKey?.Trim();
            if (!string.IsNullOrEmpty(tenant))
            {
                var exact = rules.FirstOrDefault(
                    r => !string.IsNullOrWhiteSpace(r.TenantExternalKey) &&
                         string.Equals(r.TenantExternalKey, tenant, StringComparison.OrdinalIgnoreCase));
                if (exact is not null)
                {
                    return exact;
                }
            }

            var routeDefault = rules.FirstOrDefault(r => string.IsNullOrWhiteSpace(r.TenantExternalKey));
            return routeDefault ?? rules[0];
        }

        return policy.Traffic;
    }
}