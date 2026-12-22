using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using TARA.Common.Security;
using TARA.Contracts.Gateway;
using TARA.Persistence.Entities;

namespace TARA.Persistence.Gateway;

public sealed class GatewayAdminService(TaraDbContext db, IConfiguration configuration)
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public async Task EnsureEnvironmentAsync(Guid environmentId, CancellationToken cancellationToken)
    {
        if (!await db.Environments.AnyAsync(e => e.Id == environmentId, cancellationToken))
        {
            throw new KeyNotFoundException($"Environment '{environmentId}' was not found.");
        }
    }

    public async Task<IReadOnlyList<TenantDto>> ListTenantsAsync(
        Guid environmentId,
        CancellationToken cancellationToken,
        string? scopeTenantExternalKey = null)
    {
        await EnsureEnvironmentAsync(environmentId, cancellationToken);
        var query = db.Tenants.AsNoTracking().Where(t => t.EnvironmentId == environmentId);
        if (!string.IsNullOrWhiteSpace(scopeTenantExternalKey))
        {
            query = query.Where(t => t.ExternalKey == scopeTenantExternalKey);
        }

        return await query
            .OrderBy(t => t.ExternalKey)
            .Select(t => new TenantDto(t.Id, t.ExternalKey, t.Enabled))
            .ToListAsync(cancellationToken);
    }

    public async Task<TenantDto> CreateTenantAsync(Guid environmentId, CreateTenantRequest request, CancellationToken cancellationToken)
    {
        await EnsureEnvironmentAsync(environmentId, cancellationToken);
        var key = request.ExternalKey?.Trim();
        if (string.IsNullOrWhiteSpace(key))
        {
            throw new ArgumentException("ExternalKey is required.");
        }

        var entity = new TenantRecord
        {
            Id = Guid.NewGuid(),
            EnvironmentId = environmentId,
            ExternalKey = key,
            Enabled = true,
        };
        db.Tenants.Add(entity);
        await db.SaveChangesAsync(cancellationToken);
        return new TenantDto(entity.Id, entity.ExternalKey, entity.Enabled);
    }

    public async Task<TenantDto> UpdateTenantAsync(Guid environmentId, Guid tenantId, UpdateTenantRequest request, CancellationToken cancellationToken)
    {
        var entity = await db.Tenants.FirstOrDefaultAsync(
            t => t.EnvironmentId == environmentId && t.Id == tenantId,
            cancellationToken) ?? throw new KeyNotFoundException("Tenant not found.");
        entity.Enabled = request.Enabled;
        await db.SaveChangesAsync(cancellationToken);
        return new TenantDto(entity.Id, entity.ExternalKey, entity.Enabled);
    }

    public async Task<IReadOnlyList<GatewaySecurityPolicyDto>> ListSecurityPoliciesAsync(Guid environmentId, CancellationToken cancellationToken)
    {
        await EnsureEnvironmentAsync(environmentId, cancellationToken);
        var list = await db.SecurityPolicies.AsNoTracking()
            .Where(p => p.EnvironmentId == environmentId)
            .ToListAsync(cancellationToken);
        return list.Select(MapSecurity).ToList();
    }

    public async Task<GatewaySecurityPolicyDto> UpsertSecurityPolicyAsync(
        Guid environmentId,
        UpsertGatewaySecurityPolicyRequest request,
        CancellationToken cancellationToken)
    {
        await EnsureEnvironmentAsync(environmentId, cancellationToken);
        var routeId = NormalizeRouteId(request.RouteId);
        var json = JsonSerializer.Serialize(request.Security, JsonOptions);
        var existing = await db.SecurityPolicies.FirstOrDefaultAsync(
            p => p.EnvironmentId == environmentId && p.RouteId == routeId,
            cancellationToken);
        if (existing is null)
        {
            existing = new SecurityPolicyRecord
            {
                Id = Guid.NewGuid(),
                EnvironmentId = environmentId,
                RouteId = routeId,
                PolicyJson = json,
            };
            db.SecurityPolicies.Add(existing);
        }
        else
        {
            existing.PolicyJson = json;
        }

        await db.SaveChangesAsync(cancellationToken);
        return MapSecurity(existing);
    }

    public async Task<IReadOnlyList<GatewayTrafficPolicyDto>> ListTrafficPoliciesAsync(
        Guid environmentId,
        CancellationToken cancellationToken,
        Guid? scopeTenantId = null)
    {
        await EnsureEnvironmentAsync(environmentId, cancellationToken);
        var query = db.TrafficPolicies.AsNoTracking().Where(p => p.EnvironmentId == environmentId);
        if (scopeTenantId is Guid tenantId)
        {
            query = query.Where(p => p.TenantId == tenantId);
        }

        var list = await query
            .Include(p => p.Tenant)
            .ToListAsync(cancellationToken);
        return list.Select(MapTraffic).ToList();
    }

    public async Task<GatewayTrafficPolicyDto> UpsertTrafficPolicyAsync(
        Guid environmentId,
        UpsertGatewayTrafficPolicyRequest request,
        CancellationToken cancellationToken)
    {
        await EnsureEnvironmentAsync(environmentId, cancellationToken);
        if (request.TenantId is Guid tenantId &&
            !await db.Tenants.AnyAsync(t => t.EnvironmentId == environmentId && t.Id == tenantId, cancellationToken))
        {
            throw new KeyNotFoundException("Tenant not found.");
        }

        var routeId = NormalizeRouteId(request.RouteId);
        var json = JsonSerializer.Serialize(request.Traffic, JsonOptions);
        var existing = await db.TrafficPolicies.FirstOrDefaultAsync(
            p => p.EnvironmentId == environmentId && p.RouteId == routeId && p.TenantId == request.TenantId,
            cancellationToken);
        if (existing is null)
        {
            existing = new TrafficPolicyRecord
            {
                Id = Guid.NewGuid(),
                EnvironmentId = environmentId,
                RouteId = routeId,
                TenantId = request.TenantId,
                PolicyJson = json,
            };
            db.TrafficPolicies.Add(existing);
        }
        else
        {
            existing.PolicyJson = json;
        }

        await db.SaveChangesAsync(cancellationToken);
        await db.Entry(existing).Reference(x => x.Tenant).LoadAsync(cancellationToken);
        return MapTraffic(existing);
    }

    public async Task<GatewayApiKeyCreatedDto> CreateApiKeyAsync(
        Guid environmentId,
        CreateGatewayApiKeyRequest request,
        CancellationToken cancellationToken)
    {
        await EnsureEnvironmentAsync(environmentId, cancellationToken);
        if (request.TenantId is Guid tenantId &&
            !await db.Tenants.AnyAsync(t => t.EnvironmentId == environmentId && t.Id == tenantId, cancellationToken))
        {
            throw new KeyNotFoundException("Tenant not found.");
        }

        var plain = GatewayApiKeyHasher.GeneratePlainKey();
        var salt = configuration["Tara:Gateway:ApiKeySalt"] ?? "change-me-gateway-api-key-salt";
        var prefix = plain[..Math.Min(8, plain.Length)];
        var entity = new GatewayApiKeyRecord
        {
            Id = Guid.NewGuid(),
            EnvironmentId = environmentId,
            TenantId = request.TenantId,
            KeyHash = GatewayApiKeyHasher.Hash(plain, salt),
            Prefix = prefix,
            Label = request.Label,
            CreatedUtc = DateTime.UtcNow,
        };
        db.GatewayApiKeys.Add(entity);
        await db.SaveChangesAsync(cancellationToken);
        return new GatewayApiKeyCreatedDto(entity.Id, plain, prefix, entity.TenantId);
    }

    public async Task RevokeApiKeyAsync(Guid environmentId, Guid keyId, CancellationToken cancellationToken)
    {
        var entity = await db.GatewayApiKeys.FirstOrDefaultAsync(
            k => k.EnvironmentId == environmentId && k.Id == keyId,
            cancellationToken) ?? throw new KeyNotFoundException("API key not found.");
        if (entity.RevokedUtc is null)
        {
            entity.RevokedUtc = DateTime.UtcNow;
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    public async Task<IReadOnlyList<GatewayApiKeyDto>> ListApiKeysAsync(
        Guid environmentId,
        CancellationToken cancellationToken,
        Guid? scopeTenantId = null)
    {
        await EnsureEnvironmentAsync(environmentId, cancellationToken);
        var query = db.GatewayApiKeys.AsNoTracking().Where(k => k.EnvironmentId == environmentId);
        if (scopeTenantId is Guid tenantId)
        {
            query = query.Where(k => k.TenantId == tenantId);
        }

        return await query
            .OrderByDescending(k => k.CreatedUtc)
            .Select(k => new GatewayApiKeyDto(k.Id, k.Prefix, k.TenantId, k.RevokedUtc))
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<GatewayJwtRevocationDto>> ListRevokedJwtsAsync(
        Guid environmentId,
        CancellationToken cancellationToken,
        string? scopeTenantExternalKey = null)
    {
        await EnsureEnvironmentAsync(environmentId, cancellationToken);
        var query = db.RevokedJwts.AsNoTracking().Where(j => j.EnvironmentId == environmentId);
        if (!string.IsNullOrWhiteSpace(scopeTenantExternalKey))
        {
            query = query.Where(j => j.TenantExternalKey == scopeTenantExternalKey);
        }

        return await query
            .OrderByDescending(j => j.RevokedUtc)
            .Select(j => new GatewayJwtRevocationDto(j.Id, j.JwtId, j.TenantExternalKey, j.RevokedUtc))
            .ToListAsync(cancellationToken);
    }

    public async Task<GatewayJwtRevocationDto> RevokeJwtAsync(
        Guid environmentId,
        RevokeGatewayJwtRequest request,
        CancellationToken cancellationToken)
    {
        await EnsureEnvironmentAsync(environmentId, cancellationToken);
        var jwtId = request.JwtId?.Trim();
        if (string.IsNullOrWhiteSpace(jwtId))
        {
            throw new ArgumentException("JwtId is required.");
        }

        var existing = await db.RevokedJwts.FirstOrDefaultAsync(
            j => j.EnvironmentId == environmentId && j.JwtId == jwtId,
            cancellationToken);
        if (existing is not null)
        {
            return new GatewayJwtRevocationDto(existing.Id, existing.JwtId, existing.TenantExternalKey, existing.RevokedUtc);
        }

        var entity = new RevokedJwtRecord
        {
            Id = Guid.NewGuid(),
            EnvironmentId = environmentId,
            JwtId = jwtId,
            TenantExternalKey = request.TenantExternalKey?.Trim(),
            RevokedUtc = DateTime.UtcNow,
        };
        db.RevokedJwts.Add(entity);
        await db.SaveChangesAsync(cancellationToken);
        return new GatewayJwtRevocationDto(entity.Id, entity.JwtId, entity.TenantExternalKey, entity.RevokedUtc);
    }

    public async Task<Guid?> ResolveTenantIdByExternalKeyAsync(
        Guid environmentId,
        string tenantExternalKey,
        CancellationToken cancellationToken)
    {
        return await db.Tenants.AsNoTracking()
            .Where(t => t.EnvironmentId == environmentId && t.ExternalKey == tenantExternalKey)
            .Select(t => (Guid?)t.Id)
            .FirstOrDefaultAsync(cancellationToken);
    }

    private static string? NormalizeRouteId(string? routeId) =>
        string.IsNullOrWhiteSpace(routeId) ? null : routeId.Trim();

    private static GatewaySecurityPolicyDto MapSecurity(SecurityPolicyRecord record)
    {
        var spec = JsonSerializer.Deserialize<GatewayRouteSecuritySpec>(record.PolicyJson, JsonOptions)
            ?? new GatewayRouteSecuritySpec();
        return new GatewaySecurityPolicyDto(record.Id, record.RouteId, spec);
    }

    private static GatewayTrafficPolicyDto MapTraffic(TrafficPolicyRecord record)
    {
        var spec = JsonSerializer.Deserialize<GatewayRouteTrafficSpec>(record.PolicyJson, JsonOptions)
            ?? new GatewayRouteTrafficSpec();
        return new GatewayTrafficPolicyDto(record.Id, record.RouteId, record.TenantId, spec);
    }
}