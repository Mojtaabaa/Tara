using System.Text.Json;
using System.Collections.Concurrent;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using TARA.Common.Links;
using TARA.Contracts.Links;
using TARA.Contracts.Security;
using TARA.Persistence.Entities;

namespace TARA.Persistence.Links;

public sealed record LinkApiConsumerAuthenticationResult(
    bool Authenticated,
    ClaimsPrincipal? Principal,
    LinkApiConsumerDto? Consumer,
    int StatusCode,
    string? Code,
    string? Message);

public sealed class LinkApiConsumerService(
    TaraDbContext db,
    LinkTenantStore tenants,
    LinkEventPublisher events)
{

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static string CurrentEtag(LinkApiConsumerRecord row) =>
        LinkEtag.Format(LinkEtag.Compute(row.RowVersion, row.UpdatedUtc, row.Id));

    public async Task<IReadOnlyList<LinkApiConsumerDto>> ListAsync(LinkAccessContext access, CancellationToken cancellationToken)
    {
        await tenants.EnsureEnvironmentAsync(access.EnvironmentId, cancellationToken);
        var query = db.LinkApiConsumers.AsNoTracking().Where(c => c.EnvironmentId == access.EnvironmentId);
        if (access.IsTenantScoped) query = query.Where(c => c.TenantId == access.TenantId);
        var rows = await query.OrderByDescending(c => c.CreatedUtc).ToListAsync(cancellationToken);
        return rows.Select(Map).ToList();
    }

    public async Task<LinkApiConsumerDto> GetAsync(LinkAccessContext access, Guid consumerId, CancellationToken cancellationToken)
    {
        var row = await FindAsync(access, consumerId, tracking: false, cancellationToken);
        return Map(row);
    }

    public async Task<LinkApiConsumerCreatedDto> CreateAsync(LinkAccessContext access, CreateLinkApiConsumerRequest request, CancellationToken cancellationToken)
    {
        await tenants.EnsureEnvironmentAsync(access.EnvironmentId, cancellationToken);
        var tenantId = access.IsTenantScoped ? access.TenantId : request.TenantId;
        if (request.TenantId.HasValue && access.IsTenantScoped && request.TenantId != access.TenantId)
            throw new LinkForbiddenException("Cross-tenant API consumer is not allowed.");
        if (tenantId.HasValue)
        {
            var exists = await db.Tenants.AsNoTracking().AnyAsync(t => t.EnvironmentId == access.EnvironmentId && t.Id == tenantId, cancellationToken);
            if (!exists) throw new LinkNotFoundException("Tenant was not found.");
        }
        if (request.ApplicationId.HasValue)
        {
            var appOk = await db.LinkApplications.AsNoTracking().AnyAsync(a =>
                a.Id == request.ApplicationId.Value && a.EnvironmentId == access.EnvironmentId &&
                (!tenantId.HasValue || a.TenantId == tenantId.Value), cancellationToken);
            if (!appOk) throw new LinkValidationException(["Application was not found for this scope."]);
        }
        var name = ValidateName(request.Name);
        var scopes = ValidateScopes(request.Scopes, defaultScopes: true);
        var cidrs = ValidateCidrs(request.AllowedIpCidrs);
        var expires = ValidateExpiry(request.ExpiresUtc);
        var (prefix, secret, hash) = GenerateCredential();
        var now = DateTime.UtcNow;
        var row = new LinkApiConsumerRecord
        {
            Id = Guid.NewGuid(), EnvironmentId = access.EnvironmentId, TenantId = tenantId, ApplicationId = request.ApplicationId,
            Name = name, KeyPrefix = prefix, KeyHash = hash, ScopesJson = LinkEnterpriseJson.Serialize(scopes),
            AllowedIpCidrsJson = LinkEnterpriseJson.Serialize(cidrs), IsActive = true, CreatedUtc = now, UpdatedUtc = now, CreatedBy = access.Actor,
            ExpiresUtc = expires, TotalRequests = 0,
        };
        db.LinkApiConsumers.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        await events.PublishAccessAsync(access, "tara.link.api_consumer.created", tenantId, null,
            new { consumerId = row.Id, name = row.Name, scopes, expiresUtc = row.ExpiresUtc }, cancellationToken);
        return new LinkApiConsumerCreatedDto(Map(row), secret);
    }

    public async Task<LinkApiConsumerDto> UpdateAsync(LinkAccessContext access, Guid consumerId, UpdateLinkApiConsumerRequest request, string? ifMatch, CancellationToken cancellationToken)
    {
        var row = await FindAsync(access, consumerId, tracking: true, cancellationToken);
        LinkEtag.EnsureIfMatch(ifMatch, CurrentEtag(row));
        if (request.Name is not null) row.Name = ValidateName(request.Name);
        if (request.Scopes is not null) row.ScopesJson = LinkEnterpriseJson.Serialize(ValidateScopes(request.Scopes, defaultScopes: false));
        if (request.AllowedIpCidrs is not null) row.AllowedIpCidrsJson = LinkEnterpriseJson.Serialize(ValidateCidrs(request.AllowedIpCidrs));
        if (request.ClearExpires) row.ExpiresUtc = null; else if (request.ExpiresUtc.HasValue) row.ExpiresUtc = ValidateExpiry(request.ExpiresUtc);
        row.UpdatedUtc = DateTime.UtcNow;
        if (request.ClearApplication) row.ApplicationId = null;
        else if (request.ApplicationId.HasValue)
        {
            var appOk = await db.LinkApplications.AsNoTracking().AnyAsync(a =>
                a.Id == request.ApplicationId.Value && a.EnvironmentId == row.EnvironmentId &&
                (!row.TenantId.HasValue || a.TenantId == row.TenantId.Value), cancellationToken);
            if (!appOk) throw new LinkValidationException(["Application was not found for this scope."]);
            row.ApplicationId = request.ApplicationId;
        }
        await db.SaveChangesAsync(cancellationToken);
        await events.PublishAccessAsync(access, "tara.link.api_consumer.updated", row.TenantId, null,
            new { consumerId = row.Id, name = row.Name }, cancellationToken);
        return await GetAsync(access, consumerId, cancellationToken);
    }

    public async Task<LinkApiConsumerCreatedDto> RotateAsync(LinkAccessContext access, Guid consumerId, RotateLinkApiConsumerRequest request, string? ifMatch, CancellationToken cancellationToken)
    {
        var row = await FindAsync(access, consumerId, tracking: true, cancellationToken);
        LinkEtag.EnsureIfMatch(ifMatch, CurrentEtag(row));
        if (row.RevokedUtc.HasValue) throw new LinkConflictException("Revoked consumers cannot be rotated.", "consumer_revoked");
        var (prefix, secret, hash) = GenerateCredential();
        row.KeyPrefix = prefix;
        row.KeyHash = hash;
        row.UpdatedUtc = DateTime.UtcNow;
        if (request.NewExpiresUtc.HasValue) row.ExpiresUtc = ValidateExpiry(request.NewExpiresUtc);
        await db.SaveChangesAsync(cancellationToken);
        await events.PublishAccessAsync(access, "tara.link.api_consumer.rotated", row.TenantId, null,
            new { consumerId = row.Id, keyPrefix = prefix, expiresUtc = row.ExpiresUtc }, cancellationToken);
        return new LinkApiConsumerCreatedDto(Map(row), secret);
    }

    public Task<LinkApiConsumerDto> DeactivateAsync(LinkAccessContext access, Guid consumerId, string? ifMatch, CancellationToken cancellationToken) =>
        SetStateAsync(access, consumerId, ifMatch, active: false, revoke: false, cancellationToken);

    public Task<LinkApiConsumerDto> ActivateAsync(LinkAccessContext access, Guid consumerId, string? ifMatch, CancellationToken cancellationToken) =>
        SetStateAsync(access, consumerId, ifMatch, active: true, revoke: false, cancellationToken);

    public Task<LinkApiConsumerDto> RevokeAsync(LinkAccessContext access, Guid consumerId, string? ifMatch, CancellationToken cancellationToken) =>
        SetStateAsync(access, consumerId, ifMatch, active: false, revoke: true, cancellationToken);

    private async Task<LinkApiConsumerDto> SetStateAsync(LinkAccessContext access, Guid consumerId, string? ifMatch, bool active, bool revoke, CancellationToken cancellationToken)
    {
        var row = await FindAsync(access, consumerId, tracking: true, cancellationToken);
        LinkEtag.EnsureIfMatch(ifMatch, CurrentEtag(row));
        if (revoke)
        {
            row.RevokedUtc ??= DateTime.UtcNow;
            row.IsActive = false;
        }
        else
        {
            if (active && row.RevokedUtc.HasValue)
                throw new LinkConflictException("Revoked consumers cannot be reactivated; issue a new credential.", "consumer_revoked");
            row.IsActive = active;
        }
        row.UpdatedUtc = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        await events.PublishAccessAsync(access, revoke ? "tara.link.api_consumer.revoked" : active ? "tara.link.api_consumer.activated" : "tara.link.api_consumer.deactivated",
            row.TenantId, null, new { consumerId = row.Id, active = row.IsActive, revoked = row.RevokedUtc.HasValue }, cancellationToken);
        return await GetAsync(access, consumerId, cancellationToken);
    }

    public async Task<LinkApiConsumerUsageDto> GetUsageAsync(LinkAccessContext access, Guid consumerId, CancellationToken cancellationToken)
    {
        var row = await FindAsync(access, consumerId, tracking: false, cancellationToken);
        var since = DateTime.UtcNow.AddHours(-24);
        var buckets = await db.LinkApiConsumerUsage.AsNoTracking()
            .Where(u => u.ConsumerId == consumerId && u.HourUtc >= since)
            .OrderByDescending(u => u.HourUtc).Take(24).ToListAsync(cancellationToken);
        var effective = await db.LinkEnterprisePolicies.AsNoTracking()
            .Where(p => p.EnvironmentId == row.EnvironmentId && (p.TenantId == null || p.TenantId == row.TenantId))
            .ToListAsync(cancellationToken);
        var limits = effective.Select(p => p.ApiRequestsPerMinute).Where(v => v.HasValue).Select(v => v!.Value).ToList();
        var quota = limits.Count > 0 ? limits.Min() : 0;
        return new LinkApiConsumerUsageDto(row.Id, row.Name, row.TotalRequests,
            buckets.Sum(b => b.Requests), row.LastUsedUtc,
            buckets.Select(b => new LinkApiConsumerUsageBucketDto(b.HourUtc, b.Requests)).ToList(),
            quota, quota > 0 ? $"apiRequestsPerMinute={quota}" : "unlimited");
    }

    public async Task<LinkApiConsumerAuthenticationResult> AuthenticateAsync(
        string? apiKey, Guid environmentId, string? remoteIp, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
            return new(false, null, null, 401, "invalid_api_key", "API key is required.");
        var trimmed = apiKey.Trim();
        var dot = trimmed.IndexOf('.');
        if (dot <= 0 || dot == trimmed.Length - 1 || !trimmed.StartsWith("tara_l4_", StringComparison.Ordinal))
            return new(false, null, null, 401, "invalid_api_key", "API key is invalid.");
        var prefix = trimmed[..dot];
        var secret = trimmed[(dot + 1)..];
        var row = await db.LinkApiConsumers.AsNoTracking().FirstOrDefaultAsync(c =>
            c.KeyPrefix == prefix && c.EnvironmentId == environmentId, cancellationToken);
        if (row is null)
            return new(false, null, null, 401, "invalid_api_key", "API key is invalid.");
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(secret))).ToLowerInvariant();
        if (!CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(hash), Encoding.ASCII.GetBytes(row.KeyHash)))
            return new(false, null, null, 401, "invalid_api_key", "API key is invalid.");
        if (row.RevokedUtc.HasValue)
            return new(false, null, null, 401, "consumer_revoked", "API consumer credential was revoked.");
        if (!row.IsActive)
            return new(false, null, null, 401, "consumer_inactive", "API consumer is inactive.");
        if (row.ExpiresUtc.HasValue && row.ExpiresUtc.Value <= DateTime.UtcNow)
            return new(false, null, null, 401, "consumer_expired", "API consumer credential expired.");
        var allowedCidrs = LinkEnterpriseJson.ReadStringList(row.AllowedIpCidrsJson);
        if (allowedCidrs.Count > 0)
        {
            if (!System.Net.IPAddress.TryParse(remoteIp ?? string.Empty, out var ip) ||
                !allowedCidrs.Any(c => LinkCidrMatcher.TryParse(c, out var block) && block is not null && block.Contains(ip)))
                return new(false, null, null, 403, "consumer_ip_not_allowed", "Client IP is not allowed for this API consumer.");
        }
        var denied = await LinkSqlCoordination.ExecuteWithAppLockAsync<LinkApiConsumerAuthenticationResult?>(
            db, $"tara-link-consumer-auth:{row.Id:N}", async () =>
            {
                var now = DateTime.UtcNow;
                var minute = new DateTime(now.Year, now.Month, now.Day, now.Hour, now.Minute, 0, DateTimeKind.Utc);
                var policies = await db.LinkEnterprisePolicies.AsNoTracking()
                    .Where(p => p.EnvironmentId == environmentId && (p.TenantId == null || p.TenantId == row.TenantId))
                    .Select(p => p.ApiRequestsPerMinute).ToListAsync(cancellationToken);
                var quotaValues = policies.Where(v => v.HasValue).Select(v => v!.Value).ToList();
                var quota = quotaValues.Count > 0 ? quotaValues.Min() : 0;
                if (quota > 0)
                {
                    var counter = await db.LinkQuotaCounters.FirstOrDefaultAsync(c =>
                        c.EnvironmentId == environmentId && c.TenantId == row.TenantId && c.CounterType == $"api_consumer:{row.Id:N}" &&
                        c.PeriodStartUtc == minute, cancellationToken);
                    if (counter is null)
                    {
                        counter = new LinkQuotaCounterRecord
                        {
                            Id = Guid.NewGuid(), EnvironmentId = environmentId, TenantId = row.TenantId,
                            CounterType = $"api_consumer:{row.Id:N}", PeriodStartUtc = minute, Value = 0,
                        };
                        db.LinkQuotaCounters.Add(counter);
                    }
                    if (counter.Value >= quota)
                    {
                        db.ChangeTracker.Clear();
                        return new LinkApiConsumerAuthenticationResult(false, null, null, 429, "consumer_rate_limit_exceeded", "API consumer request quota exceeded.");
                    }
                    counter.Value++;
                }
                var tracked = await db.LinkApiConsumers.FirstOrDefaultAsync(c => c.Id == row.Id, cancellationToken);
                if (tracked is null)
                    return new LinkApiConsumerAuthenticationResult(false, null, null, 401, "invalid_api_key", "API key is invalid.");
                tracked.TotalRequests += 1;
                tracked.LastUsedUtc = now;
                var hour = new DateTime(now.Year, now.Month, now.Day, now.Hour, 0, 0, DateTimeKind.Utc);
                var bucket = await db.LinkApiConsumerUsage.FirstOrDefaultAsync(u =>
                    u.ConsumerId == row.Id && u.HourUtc == hour, cancellationToken);
                if (bucket is null)
                {
                    bucket = new LinkApiConsumerUsageRecord { Id = Guid.NewGuid(), ConsumerId = row.Id, EnvironmentId = environmentId, HourUtc = hour, Requests = 0 };
                    db.LinkApiConsumerUsage.Add(bucket);
                }
                bucket.Requests += 1;
                await db.SaveChangesAsync(cancellationToken);
                return null;
            }, cancellationToken);
        if (denied is not null) return denied;

        string? tenantKey = null;
        if (row.TenantId.HasValue)
            tenantKey = await db.Tenants.AsNoTracking().Where(t => t.Id == row.TenantId.Value).Select(t => t.ExternalKey).FirstOrDefaultAsync(cancellationToken);
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, row.Id.ToString("D")),
            new(ClaimTypes.Name, $"apiconsumer:{row.Name}"),
            new(ClaimTypes.Role, "ApiConsumer"),
            new(TaraClaimTypes.EnvironmentId, row.EnvironmentId.ToString("D")),
            new("tara:consumer_id", row.Id.ToString("D")),
        };
        if (!string.IsNullOrWhiteSpace(tenantKey)) claims.Add(new Claim(TaraClaimTypes.TenantExternalKey, tenantKey));
        foreach (var scope in LinkEnterpriseJson.ReadStringList(row.ScopesJson)) claims.Add(new Claim(TaraClaimTypes.Permission, scope));
        var identity = new ClaimsIdentity(claims, "TaraApiConsumer");
        return new(true, new ClaimsPrincipal(identity), Map(row), 200, null, null);
    }

    private async Task<LinkApiConsumerRecord> FindAsync(LinkAccessContext access, Guid consumerId, bool tracking, CancellationToken cancellationToken)
    {
        var query = db.LinkApiConsumers.Where(c => c.Id == consumerId && c.EnvironmentId == access.EnvironmentId);
        if (access.IsTenantScoped) query = query.Where(c => c.TenantId == access.TenantId);
        if (!tracking) query = query.AsNoTracking();
        return await query.FirstOrDefaultAsync(cancellationToken) ?? throw new LinkNotFoundException("API consumer was not found.");
    }

    private static (string Prefix, string Secret, string Hash) GenerateCredential()
    {
        var prefix = "tara_l4_" + Convert.ToHexString(RandomNumberGenerator.GetBytes(8)).ToLowerInvariant();
        var secret = Base64Url(RandomNumberGenerator.GetBytes(32));
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(secret))).ToLowerInvariant();
        return (prefix, $"{prefix}.{secret}", hash);
    }

    private static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    private static string ValidateName(string? name)
    {
        var value = name?.Trim() ?? string.Empty;
        if (value.Length is 0 or > 128 || value.Any(char.IsControl))
            throw new LinkValidationException(["API consumer name must be between 1 and 128 characters."]);
        return value;
    }

    private static IReadOnlyList<string> ValidateScopes(IReadOnlyList<string>? scopes, bool defaultScopes)
    {
        var source = scopes is { Count: > 0 } ? scopes : defaultScopes
            ? [LinkPermissions.View, LinkPermissions.Create, LinkPermissions.Update, LinkPermissions.AnalyticsView]
            : [];
        var normalized = source.Select(s => s?.Trim() ?? string.Empty).Where(s => s.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var invalid = normalized.Where(s => !LinkPermissionCatalog.All.Contains(s, StringComparer.OrdinalIgnoreCase)).ToList();
        if (invalid.Count > 0)
            throw new LinkValidationException([$"Unknown scope(s): {string.Join(", ", invalid)}."]);
        if (!defaultScopes && normalized.Count == 0)
            throw new LinkValidationException(["At least one scope is required."]);
        return normalized.Select(s => LinkPermissionCatalog.All.First(a => string.Equals(a, s, StringComparison.OrdinalIgnoreCase))).ToList();
    }

    private static IReadOnlyList<string> ValidateCidrs(IReadOnlyList<string>? cidrs)
    {
        var list = (cidrs ?? []).Select(c => c?.Trim() ?? string.Empty).Where(c => c.Length > 0).Distinct(StringComparer.Ordinal).ToList();
        if (list.Count > 20) throw new LinkValidationException(["At most 20 IP CIDR entries are allowed."]);
        if (list.Any(c => !LinkCidrMatcher.TryParse(c, out _)))
            throw new LinkValidationException(["AllowedIpCidrs contains an invalid CIDR."]);
        return list;
    }

    private static DateTime? ValidateExpiry(DateTime? expiresUtc)
    {
        if (expiresUtc is null) return null;
        var value = expiresUtc.Value.Kind == DateTimeKind.Utc ? expiresUtc.Value : expiresUtc.Value.ToUniversalTime();
        if (value <= DateTime.UtcNow) throw new LinkValidationException(["ExpiresUtc must be in the future."]);
        if (value > DateTime.UtcNow.AddYears(5)) throw new LinkValidationException(["ExpiresUtc must be within five years."]);
        return value;
    }

    public static LinkApiConsumerDto Map(LinkApiConsumerRecord row) =>
        new(row.Id, row.EnvironmentId, row.TenantId, row.ApplicationId, row.Name, row.KeyPrefix,
            LinkEnterpriseJson.ReadStringList(row.ScopesJson), LinkEnterpriseJson.ReadStringList(row.AllowedIpCidrsJson),
            row.IsActive && row.RevokedUtc is null, row.CreatedUtc, row.ExpiresUtc, row.RevokedUtc, row.LastUsedUtc, row.CreatedBy,
            CurrentEtag(row));
}
