using Microsoft.EntityFrameworkCore;
using TARA.Persistence.Entities;

namespace TARA.Persistence.Links;

public sealed class LinkNotFoundException(string message) : Exception(message);
public sealed class LinkConflictException(string message, string code = "conflict") : Exception(message)
{
    public string Code { get; } = code;
}
public sealed class LinkPreconditionRequiredException(string message) : Exception(message);
public sealed class LinkPreconditionFailedException(string message) : Exception(message);
public sealed class LinkForbiddenException(string message) : Exception(message);
public sealed class LinkPolicyException(IReadOnlyList<string> errors) : Exception(string.Join(" ", errors))
{
    public IReadOnlyList<string> Errors { get; } = errors;
}
public sealed class LinkValidationException(IReadOnlyList<string> errors) : Exception(string.Join(" ", errors))
{
    public IReadOnlyList<string> Errors { get; } = errors;
}
public sealed class LinkFeatureDisabledException(string message = "TARA Link feature is disabled.") : Exception(message);
public sealed class LinkQuotaExceededException(string quota, int? limit, int current, bool rateLimited = false) : Exception($"Quota '{quota}' exceeded ({current}/{limit ?? int.MaxValue}).")
{
    public string Quota { get; } = quota;
    public int? Limit { get; } = limit;
    public int Current { get; } = current;
    public bool RateLimited { get; } = rateLimited;
    public int RetryAfterSeconds => RateLimited ? 60 : 0;
}

public sealed record LinkAccessContext(
    Guid EnvironmentId,
    string Actor,
    bool IsAdmin,
    bool IsTenantScoped,
    Guid? TenantId,
    IReadOnlySet<string> Permissions,
    string? TraceId)
{
    public bool HasPermission(string permission) => Permissions.Contains(permission);
}

public sealed class LinkTenantStore(TaraDbContext db)
{
    public const string DefaultTenantExternalKey = "default";

    public async Task EnsureEnvironmentAsync(Guid environmentId, CancellationToken cancellationToken)
    {
        if (!await db.Environments.AnyAsync(e => e.Id == environmentId, cancellationToken))
            throw new LinkNotFoundException($"Environment '{environmentId}' was not found.");
    }

    public async Task<TenantRecord> GetOrCreateDefaultTenantAsync(Guid environmentId, CancellationToken cancellationToken)
    {
        await EnsureEnvironmentAsync(environmentId, cancellationToken);
        var existing = await db.Tenants.FirstOrDefaultAsync(
            t => t.EnvironmentId == environmentId && t.ExternalKey == DefaultTenantExternalKey,
            cancellationToken);
        if (existing is not null)
            return existing;

        var tenant = new TenantRecord
        {
            Id = Guid.NewGuid(),
            EnvironmentId = environmentId,
            ExternalKey = DefaultTenantExternalKey,
            Enabled = true,
        };
        db.Tenants.Add(tenant);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            db.Entry(tenant).State = EntityState.Detached;
            existing = await db.Tenants.FirstOrDefaultAsync(
                t => t.EnvironmentId == environmentId && t.ExternalKey == DefaultTenantExternalKey,
                cancellationToken);
            if (existing is not null)
                return existing;
            throw;
        }

        return tenant;
    }

    public async Task<TenantRecord> ResolveForRequestAsync(
        Guid environmentId,
        LinkAccessContext access,
        Guid? requestedTenantId,
        CancellationToken cancellationToken)
    {
        await EnsureEnvironmentAsync(environmentId, cancellationToken);

        if (access.IsTenantScoped)
        {
            var scopedId = access.TenantId ?? throw new LinkForbiddenException("Tenant scope is required.");
            if (requestedTenantId.HasValue && requestedTenantId.Value != scopedId)
                throw new LinkForbiddenException("Cross-tenant operation is not allowed.");
            var tenant = await db.Tenants.FirstOrDefaultAsync(
                t => t.EnvironmentId == environmentId && t.Id == scopedId,
                cancellationToken) ?? throw new LinkForbiddenException("Tenant scope is invalid.");
            return tenant;
        }

        if (requestedTenantId.HasValue)
        {
            var tenant = await db.Tenants.FirstOrDefaultAsync(
                t => t.EnvironmentId == environmentId && t.Id == requestedTenantId.Value,
                cancellationToken) ?? throw new LinkNotFoundException("Tenant not found.");
            return tenant;
        }

        return await GetOrCreateDefaultTenantAsync(environmentId, cancellationToken);
    }

    public async Task<TenantRecord> ResolveByExternalKeyAsync(
        Guid environmentId,
        string externalKey,
        CancellationToken cancellationToken)
    {
        var key = externalKey.Trim();
        var tenant = await db.Tenants.AsNoTracking().FirstOrDefaultAsync(
            t => t.EnvironmentId == environmentId && t.ExternalKey == key,
            cancellationToken);
        if (tenant is null)
            throw new LinkForbiddenException("Unknown tenant scope.");
        return tenant;
    }

    public async Task<Guid?> ResolveTenantIdByExternalKeyAsync(
        Guid environmentId,
        string externalKey,
        CancellationToken cancellationToken)
    {
        var key = externalKey.Trim();
        return await db.Tenants.AsNoTracking()
            .Where(t => t.EnvironmentId == environmentId && t.ExternalKey == key)
            .Select(t => (Guid?)t.Id)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public IQueryable<LinkDomainRecord> ScopeDomains(IQueryable<LinkDomainRecord> query, LinkAccessContext access)
    {
        query = query.Where(d => d.EnvironmentId == access.EnvironmentId);
        if (access.IsTenantScoped)
        {
            var tenantId = access.TenantId ?? Guid.Empty;
            query = query.Where(d => d.TenantId == tenantId);
        }

        return query;
    }

    public IQueryable<LinkRecord> ScopeLinks(IQueryable<LinkRecord> query, LinkAccessContext access)
    {
        query = query.Where(l => l.EnvironmentId == access.EnvironmentId);
        if (access.IsTenantScoped)
        {
            var tenantId = access.TenantId ?? Guid.Empty;
            query = query.Where(l => l.TenantId == tenantId);
        }

        return query;
    }
}

public static class LinkEtag
{
    public static string Compute(byte[]? rowVersion, DateTime updatedUtc, Guid id)
    {
        if (rowVersion is { Length: > 0 })
            return Convert.ToBase64String(rowVersion);
        var fallback = $"{id:N}:{updatedUtc.Ticks}";
        return Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(fallback));
    }

    public static string Format(string token) => $"\"{token}\"";

    public static string? NormalizeIfMatch(string? header)
    {
        if (string.IsNullOrWhiteSpace(header))
            return null;
        var trimmed = header.Trim();
        if (trimmed.StartsWith("W/", StringComparison.Ordinal))
            trimmed = trimmed[2..].Trim();
        return trimmed.Trim('"');
    }

    public static void EnsureIfMatch(string? header, string currentToken)
    {
        var supplied = NormalizeIfMatch(header);
        if (string.IsNullOrEmpty(supplied))
            throw new LinkPreconditionRequiredException("If-Match header is required.");
        if (!string.Equals(supplied, NormalizeIfMatch(currentToken), StringComparison.Ordinal))
            throw new LinkPreconditionFailedException("The resource was modified by another request.");
    }
}
