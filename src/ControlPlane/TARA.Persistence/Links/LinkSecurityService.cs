using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using TARA.Application.Abstractions;
using TARA.Common.Links;
using TARA.Contracts.Links;
using TARA.Persistence.Entities;

namespace TARA.Persistence.Links;

/// <summary>
/// L2 security operations: SQL-authoritative password hashing/verification and atomic usage limits.
/// The password hash never enters snapshots, logs, analytics, exports or API responses.
/// </summary>
public sealed partial class LinkSecurityService(
    TaraDbContext db,
    LinkTenantStore tenants,
    IOutboxWriter outbox,
    ILinkSecurityRateLimiter rateLimiter,
    IConfiguration configuration,
    LinkCacheService? cache = null)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> InMemoryUsageLocks = new();

    public async Task<LinkSecuritySettingsDto> GetAsync(
        LinkAccessContext access,
        Guid linkId,
        CancellationToken cancellationToken)
    {
        var link = await FindScopedAsync(access, linkId, cancellationToken)
                   ?? throw new LinkNotFoundException("Link was not found.");
        return Map(link);
    }

    public async Task<LinkSecuritySettingsDto> SetPasswordAsync(
        LinkAccessContext access,
        Guid linkId,
        string password,
        string? ifMatch,
        CancellationToken cancellationToken)
    {
        var errors = LinkPasswordHasher.ValidatePassword(password);
        if (errors.Count > 0)
            throw new LinkValidationException(errors);

        var link = await FindScopedAsync(access, linkId, cancellationToken, tracking: true)
                   ?? throw new LinkNotFoundException("Link was not found.");
        EnsureNotDeleted(link);
        EnsureIfMatch(ifMatch, link);

        var now = DateTime.UtcNow;
        link.PasswordHash = LinkPasswordHasher.Hash(password);
        link.PasswordUpdatedUtc = now;
        link.UpdatedUtc = now;
        link.UpdatedBy = access.Actor;
        await SaveAsync(cancellationToken);
        if (cache is { Enabled: true }) await cache.InvalidateEnvironmentAsync(access.EnvironmentId, cancellationToken);
        await EnqueueAsync("tara.link.security.password_changed", link, access, cancellationToken);
        return await GetAsync(access, linkId, cancellationToken);
    }

    public async Task<LinkSecuritySettingsDto> ClearPasswordAsync(
        LinkAccessContext access,
        Guid linkId,
        string? ifMatch,
        CancellationToken cancellationToken)
    {
        var link = await FindScopedAsync(access, linkId, cancellationToken, tracking: true)
                   ?? throw new LinkNotFoundException("Link was not found.");
        EnsureNotDeleted(link);
        EnsureIfMatch(ifMatch, link);
        link.PasswordHash = null;
        link.PasswordUpdatedUtc = DateTime.UtcNow;
        link.UpdatedUtc = DateTime.UtcNow;
        link.UpdatedBy = access.Actor;
        await SaveAsync(cancellationToken);
        if (cache is { Enabled: true }) await cache.InvalidateEnvironmentAsync(access.EnvironmentId, cancellationToken);
        await EnqueueAsync("tara.link.security.password_cleared", link, access, cancellationToken);
        return await GetAsync(access, linkId, cancellationToken);
    }

    public async Task<LinkSecuritySettingsDto> SetUsageLimitAsync(
        LinkAccessContext access,
        Guid linkId,
        LinkUsageSettingsRequest request,
        string? ifMatch,
        CancellationToken cancellationToken)
    {
        if (request.UsageLimit is < 1 or > 1_000_000)
            throw new LinkValidationException(["UsageLimit must be between 1 and 1000000."]);

        var link = await FindScopedAsync(access, linkId, cancellationToken, tracking: true)
                   ?? throw new LinkNotFoundException("Link was not found.");
        EnsureNotDeleted(link);
        EnsureIfMatch(ifMatch, link);

        link.UsageLimit = request.UsageLimit;
        if (request.ResetUsage)
            link.UsedCount = 0;
        link.UpdatedUtc = DateTime.UtcNow;
        link.UpdatedBy = access.Actor;
        await SaveAsync(cancellationToken);
        if (cache is { Enabled: true }) await cache.InvalidateEnvironmentAsync(access.EnvironmentId, cancellationToken);
        await EnqueueAsync("tara.link.security.usage_updated", link, access, cancellationToken);
        return await GetAsync(access, linkId, cancellationToken);
    }

    public async Task<LinkSecuritySettingsDto> SetAccessPolicyAsync(
        LinkAccessContext access,
        Guid linkId,
        LinkAccessPolicyRequest request,
        string? ifMatch,
        CancellationToken cancellationToken)
    {
        var policyResult = NormalizeAccessPolicy(request.Policy);
        if (policyResult.Errors.Count > 0)
            throw new LinkValidationException(policyResult.Errors);

        if (request.RateLimitPerMinute is < 1 or > 100_000)
            throw new LinkValidationException(["RateLimitPerMinute must be between 1 and 100000."]);
        if (request.RateLimitFailOpen && !configuration.GetValue("Tara:Link:RateLimit:AllowFailOpen", false))
        {
            throw new LinkPolicyException(
                ["Fail-open rate limiting is disabled; only explicit low-risk policies approved by configuration may use it."]);
        }
        if (policyResult.Policy is not null &&
            ((policyResult.Policy.AllowedCountries is { Count: > 0 } || policyResult.Policy.DeniedCountries is { Count: > 0 }) &&
             !configuration.GetValue("Tara:Link:GeoIp:Enabled", false)))
        {
            throw new LinkPolicyException(["GeoIP access rules require an approved GeoIP source (Tara:Link:GeoIp:Enabled=true)."]);
        }
        if (policyResult.Policy?.BlockBots == true && !configuration.GetValue("Tara:Link:BotDetection:Enabled", false))
            throw new LinkPolicyException(["Bot blocking requires Tara:Link:BotDetection:Enabled=true."]);

        var link = await FindScopedAsync(access, linkId, cancellationToken, tracking: true)
                   ?? throw new LinkNotFoundException("Link was not found.");
        EnsureNotDeleted(link);
        EnsureIfMatch(ifMatch, link);

        var normalized = policyResult.Policy ?? new LinkAccessPolicyDto();
        link.AccessPolicyJson = JsonSerializer.Serialize(normalized, JsonOptions);
        link.RateLimitPerMinute = request.RateLimitPerMinute;
        link.RateLimitDistributed = request.RateLimitDistributed;
        link.RateLimitFailOpen = request.RateLimitFailOpen;
        link.UpdatedUtc = DateTime.UtcNow;
        link.UpdatedBy = access.Actor;
        await SaveAsync(cancellationToken);
        if (cache is { Enabled: true }) await cache.InvalidateEnvironmentAsync(access.EnvironmentId, cancellationToken);
        await EnqueueAsync("tara.link.security.access_policy_updated", link, access, cancellationToken);
        return await GetAsync(access, linkId, cancellationToken);
    }

    /// <summary>Internal resolver verification. Rate-limited before touching the hash and fail-closed.</summary>
    public async Task<LinkPasswordVerifyResponse> VerifyPasswordAsync(
        LinkPasswordVerifyRequest request,
        CancellationToken cancellationToken)
    {
        if (request.LinkId == Guid.Empty || request.EnvironmentId == Guid.Empty || string.IsNullOrEmpty(request.Password))
            return new LinkPasswordVerifyResponse(false, "invalid_request");

        var limit = Math.Clamp(configuration.GetValue("Tara:Link:Security:PasswordVerifyPerMinute", 10), 1, 1000);
        var clientKey = string.IsNullOrWhiteSpace(request.ClientKey) ? "unknown" : request.ClientKey.Trim();
        var decision = await rateLimiter.TryAcquireAsync(
            "pwverify",
            $"{request.EnvironmentId:N}|{request.LinkId:N}|{clientKey}",
            limit,
            cancellationToken);
        if (!decision.Allowed)
            return new LinkPasswordVerifyResponse(false, "rate_limited", decision.RetryAfterSeconds);

        var link = await db.Links.AsNoTracking().FirstOrDefaultAsync(
            l => l.Id == request.LinkId && l.EnvironmentId == request.EnvironmentId && l.DeletedUtc == null,
            cancellationToken);
        if (link is null)
            return new LinkPasswordVerifyResponse(false, "not_found");
        if (string.IsNullOrWhiteSpace(link.PasswordHash))
            return new LinkPasswordVerifyResponse(false, "not_protected");

        var valid = LinkPasswordHasher.Verify(request.Password, link.PasswordHash);
        return new LinkPasswordVerifyResponse(valid, valid ? null : "invalid_password");
    }

    /// <summary>
    /// Atomically consumes one use in SQL Server. Consumption is recorded before the redirect response;
    /// a disconnect after commit does not automatically re-enable the link (no silent reuse).
    /// </summary>
    public async Task<LinkUsageConsumeResponse> ConsumeUsageAsync(
        LinkUsageConsumeRequest request,
        CancellationToken cancellationToken)
    {
        var key = request.ConsumptionKey?.Trim();
        if (key is null || key.Length is < 8 or > 128)
            return new LinkUsageConsumeResponse(false, "invalid_consumption_key", 0, null);

        var existing = await db.LinkUsageConsumptions.AsNoTracking().FirstOrDefaultAsync(
            c => c.EnvironmentId == request.EnvironmentId && c.ConsumptionKey == key,
            cancellationToken);
        if (existing is not null)
        {
            if (existing.LinkId != request.LinkId)
                return new LinkUsageConsumeResponse(false, "idempotency_conflict", 0, null);

            var replayLink = await db.Links.AsNoTracking().FirstOrDefaultAsync(
                l => l.Id == existing.LinkId && l.EnvironmentId == existing.EnvironmentId, cancellationToken);
            if (replayLink is null)
                return new LinkUsageConsumeResponse(false, "not_found", 0, null);
            return new LinkUsageConsumeResponse(
                true,
                "consumed",
                replayLink.UsedCount,
                replayLink.UsageLimit is null ? null : Math.Max(0, replayLink.UsageLimit.Value - replayLink.UsedCount));
        }

        if (db.Database.IsRelational())
            return await ConsumeRelationalAsync(request, key, cancellationToken);

        return await ConsumeInMemoryAsync(request, key, cancellationToken);
    }

    private async Task<LinkUsageConsumeResponse> ConsumeRelationalAsync(
        LinkUsageConsumeRequest request,
        string key,
        CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var now = DateTime.UtcNow;
            var affected = await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE [links].[Links]
                SET [UsedCount] = [UsedCount] + 1,
                    [LastAccessedUtc] = {now},
                    [UpdatedUtc] = {now}
                WHERE [Id] = {request.LinkId}
                  AND [EnvironmentId] = {request.EnvironmentId}
                  AND [DeletedUtc] IS NULL
                  AND [IsEnabled] = 1
                  AND [UsageLimit] IS NOT NULL
                  AND [UsedCount] < [UsageLimit]
                  AND ([ValidFromUtc] IS NULL OR [ValidFromUtc] <= {now})
                  AND ([ValidUntilUtc] IS NULL OR [ValidUntilUtc] > {now})
                """, cancellationToken);
            if (affected == 0)
            {
                await transaction.RollbackAsync(cancellationToken);
                // Another concurrent request may have committed this same consumption key before we checked.
                var existing = await db.LinkUsageConsumptions.AsNoTracking().FirstOrDefaultAsync(
                    c => c.EnvironmentId == request.EnvironmentId && c.ConsumptionKey == key,
                    cancellationToken);
                if (existing is not null)
                {
                    if (existing.LinkId != request.LinkId)
                        return new LinkUsageConsumeResponse(false, "idempotency_conflict", 0, null);
                    return await ConsumeReplayResponseAsync(request, existing, cancellationToken);
                }
                return await ExplainFailureAsync(request, cancellationToken);
            }

            db.LinkUsageConsumptions.Add(new LinkUsageConsumptionRecord
            {
                Id = Guid.NewGuid(),
                EnvironmentId = request.EnvironmentId,
                LinkId = request.LinkId,
                ConsumptionKey = key,
                ConsumedUtc = now,
            });
            try
            {
                await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            }
            catch (DbUpdateException)
            {
                // Another concurrent request committed the same consumption key. Its increment is authoritative.
                await transaction.RollbackAsync(cancellationToken);
                db.ChangeTracker.Clear();
                var replay = await db.LinkUsageConsumptions.AsNoTracking().FirstOrDefaultAsync(
                    c => c.EnvironmentId == request.EnvironmentId && c.ConsumptionKey == key,
                    cancellationToken);
                if (replay is not null && replay.LinkId == request.LinkId)
                    return await ConsumeReplayResponseAsync(request, replay, cancellationToken);
                return new LinkUsageConsumeResponse(false, "idempotency_conflict", 0, null);
            }

            var updated = await db.Links.AsNoTracking().FirstAsync(
                l => l.Id == request.LinkId && l.EnvironmentId == request.EnvironmentId, cancellationToken);
            await outbox.EnqueueAsync(
                "tara.link.usage.consumed",
                JsonSerializer.Serialize(new
                {
                    linkId = request.LinkId,
                    environmentId = request.EnvironmentId,
                    usedCount = updated.UsedCount,
                    usageLimit = updated.UsageLimit,
                    consumedUtc = now,
                }, JsonOptions),
                cancellationToken);
            return new LinkUsageConsumeResponse(
                true,
                "consumed",
                updated.UsedCount,
                updated.UsageLimit is null ? null : Math.Max(0, updated.UsageLimit.Value - updated.UsedCount));
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    private async Task<LinkUsageConsumeResponse> ConsumeInMemoryAsync(
        LinkUsageConsumeRequest request,
        string key,
        CancellationToken cancellationToken)
    {
        var gate = InMemoryUsageLocks.GetOrAdd($"{request.EnvironmentId:N}|{request.LinkId:N}", _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(cancellationToken);
        try
        {
            db.ChangeTracker.Clear();
            var existing = await db.LinkUsageConsumptions.AsNoTracking().FirstOrDefaultAsync(
                c => c.EnvironmentId == request.EnvironmentId && c.ConsumptionKey == key,
                cancellationToken);
            if (existing is not null)
            {
                if (existing.LinkId != request.LinkId)
                    return new LinkUsageConsumeResponse(false, "idempotency_conflict", 0, null);
                return await ConsumeReplayResponseAsync(request, existing, cancellationToken);
            }

            var link = await db.Links.FirstOrDefaultAsync(
                l => l.Id == request.LinkId && l.EnvironmentId == request.EnvironmentId,
                cancellationToken);
            if (link is null || link.DeletedUtc is not null)
                return new LinkUsageConsumeResponse(false, "not_found", 0, null);
            var now = DateTime.UtcNow;
            if (!link.IsEnabled)
                return new LinkUsageConsumeResponse(false, "disabled", link.UsedCount, null);
            if (link.ValidFromUtc is not null && link.ValidFromUtc > now ||
                link.ValidUntilUtc is not null && link.ValidUntilUtc <= now)
                return new LinkUsageConsumeResponse(false, "expired", link.UsedCount, null);
            if (link.UsageLimit is null)
                return new LinkUsageConsumeResponse(false, "not_limited", link.UsedCount, null);
            if (link.UsedCount >= link.UsageLimit.Value)
                return new LinkUsageConsumeResponse(false, "limit_reached", link.UsedCount, 0);

            link.UsedCount++;
            link.LastAccessedUtc = now;
            link.UpdatedUtc = now;
            db.LinkUsageConsumptions.Add(new LinkUsageConsumptionRecord
            {
                Id = Guid.NewGuid(),
                EnvironmentId = request.EnvironmentId,
                LinkId = request.LinkId,
                ConsumptionKey = key,
                ConsumedUtc = now,
            });
            await db.SaveChangesAsync(cancellationToken);
            await outbox.EnqueueAsync(
                "tara.link.usage.consumed",
                JsonSerializer.Serialize(new
                {
                    linkId = request.LinkId,
                    environmentId = request.EnvironmentId,
                    usedCount = link.UsedCount,
                    usageLimit = link.UsageLimit,
                    consumedUtc = now,
                }, JsonOptions),
                cancellationToken);
            return new LinkUsageConsumeResponse(
                true,
                "consumed",
                link.UsedCount,
                Math.Max(0, link.UsageLimit.Value - link.UsedCount));
        }
        finally
        {
            gate.Release();
        }
    }

    private async Task<LinkUsageConsumeResponse> ConsumeReplayResponseAsync(
        LinkUsageConsumeRequest request,
        LinkUsageConsumptionRecord record,
        CancellationToken cancellationToken)
    {
        if (record.LinkId != request.LinkId)
            return new LinkUsageConsumeResponse(false, "idempotency_conflict", 0, null);
        var link = await db.Links.AsNoTracking().FirstOrDefaultAsync(
            l => l.Id == request.LinkId && l.EnvironmentId == request.EnvironmentId, cancellationToken);
        if (link is null)
            return new LinkUsageConsumeResponse(false, "not_found", 0, null);
        return new LinkUsageConsumeResponse(
            true,
            "consumed",
            link.UsedCount,
            link.UsageLimit is null ? null : Math.Max(0, link.UsageLimit.Value - link.UsedCount));
    }

    private async Task<LinkUsageConsumeResponse> ExplainFailureAsync(
        LinkUsageConsumeRequest request,
        CancellationToken cancellationToken)
    {
        var link = await db.Links.AsNoTracking().FirstOrDefaultAsync(
            l => l.Id == request.LinkId && l.EnvironmentId == request.EnvironmentId, cancellationToken);
        if (link is null || link.DeletedUtc is not null)
            return new LinkUsageConsumeResponse(false, "not_found", 0, null);
        if (!link.IsEnabled)
            return new LinkUsageConsumeResponse(false, "disabled", link.UsedCount, null);
        var now = DateTime.UtcNow;
        if (link.ValidFromUtc is not null && link.ValidFromUtc > now ||
            link.ValidUntilUtc is not null && link.ValidUntilUtc <= now)
            return new LinkUsageConsumeResponse(false, "expired", link.UsedCount, null);
        if (link.UsageLimit is null)
            return new LinkUsageConsumeResponse(false, "not_limited", link.UsedCount, null);
        return new LinkUsageConsumeResponse(false, "limit_reached", link.UsedCount, 0);
    }

    public static (LinkAccessPolicyDto? Policy, IReadOnlyList<string> Errors) NormalizeAccessPolicy(LinkAccessPolicyDto? policy)
    {
        if (policy is null)
            return (null, []);

        var errors = new List<string>();
        foreach (var (name, values) in new[]
                 {
                     ("AllowedCidrs", policy.AllowedCidrs),
                     ("DeniedCidrs", policy.DeniedCidrs),
                 })
        {
            if (values is null) continue;
            if (values.Count > 100) errors.Add($"{name} allows at most 100 CIDR entries.");
            if (!LinkCidrMatcher.TryParseList(values, out _, out var cidrErrors))
                errors.AddRange(cidrErrors.Select(e => $"{name}: {e}"));
        }

        foreach (var (name, values) in new[]
                 {
                     ("AllowedCountries", policy.AllowedCountries),
                     ("DeniedCountries", policy.DeniedCountries),
                 })
        {
            if (values is null) continue;
            if (values.Count > 100) errors.Add($"{name} allows at most 100 entries.");
            foreach (var value in values)
            {
                if (string.IsNullOrWhiteSpace(value) || !IsoCountryRegex().IsMatch(value.Trim()))
                    errors.Add($"{name} entry '{value}' must be a two-letter ISO country code.");
            }
        }

        var allowedDevices = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { "Desktop", "Mobile", "Tablet", "Bot", "Other", "Unknown" };
        foreach (var (name, values) in new[]
                 {
                     ("AllowedDevices", policy.AllowedDevices),
                     ("DeniedDevices", policy.DeniedDevices),
                 })
        {
            if (values is null) continue;
            if (values.Count > 20) errors.Add($"{name} allows at most 20 entries.");
            foreach (var value in values)
            {
                if (!allowedDevices.Contains(value?.Trim() ?? string.Empty))
                    errors.Add($"{name} entry '{value}' is not a supported device type.");
            }
        }

        foreach (var (name, values) in new[]
                 {
                     ("AllowedBrowsers", policy.AllowedBrowsers),
                     ("DeniedBrowsers", policy.DeniedBrowsers),
                     ("AllowedOperatingSystems", policy.AllowedOperatingSystems),
                     ("DeniedOperatingSystems", policy.DeniedOperatingSystems),
                 })
        {
            if (values is null) continue;
            if (values.Count > 50) errors.Add($"{name} allows at most 50 entries.");
            foreach (var value in values)
            {
                if (string.IsNullOrWhiteSpace(value) || value.Trim().Length > 64 || value.Any(char.IsControl))
                    errors.Add($"{name} contains an invalid entry.");
            }
        }

        if (errors.Count > 0)
            return (null, errors);

        var normalized = new LinkAccessPolicyDto(
            NormalizeList(policy.AllowedCidrs, v => v.Trim()),
            NormalizeList(policy.DeniedCidrs, v => v.Trim()),
            NormalizeList(policy.AllowedCountries, v => v.Trim().ToUpperInvariant()),
            NormalizeList(policy.DeniedCountries, v => v.Trim().ToUpperInvariant()),
            NormalizeList(policy.AllowedDevices, v => CanonicalDevice(v)),
            NormalizeList(policy.DeniedDevices, v => CanonicalDevice(v)),
            NormalizeList(policy.AllowedBrowsers, v => v.Trim()),
            NormalizeList(policy.DeniedBrowsers, v => v.Trim()),
            NormalizeList(policy.AllowedOperatingSystems, v => v.Trim()),
            NormalizeList(policy.DeniedOperatingSystems, v => v.Trim()),
            policy.BlockBots);
        return (normalized, []);
    }

    public static LinkAccessPolicyDto ParseAccessPolicy(string? json)
    {
        if (string.IsNullOrWhiteSpace(json) || json == "{}")
            return new LinkAccessPolicyDto();
        try
        {
            return JsonSerializer.Deserialize<LinkAccessPolicyDto>(json, JsonOptions) ?? new LinkAccessPolicyDto();
        }
        catch (JsonException)
        {
            return new LinkAccessPolicyDto();
        }
    }

    private static IReadOnlyList<string>? NormalizeList(IReadOnlyList<string>? values, Func<string, string> selector) =>
        values is null || values.Count == 0
            ? null
            : values.Select(selector).Where(v => v.Length > 0).Distinct(StringComparer.Ordinal).ToList();

    private static string CanonicalDevice(string? value)
    {
        var trimmed = value?.Trim() ?? string.Empty;
        foreach (var candidate in new[] { "Desktop", "Mobile", "Tablet", "Bot", "Other", "Unknown" })
        {
            if (string.Equals(candidate, trimmed, StringComparison.OrdinalIgnoreCase))
                return candidate;
        }

        return trimmed;
    }

    private async Task<LinkRecord?> FindScopedAsync(
        LinkAccessContext access,
        Guid linkId,
        CancellationToken cancellationToken,
        bool tracking = false)
    {
        await tenants.EnsureEnvironmentAsync(access.EnvironmentId, cancellationToken);
        var query = tenants.ScopeLinks(db.Links, access);
        if (!tracking) query = query.AsNoTracking();
        return await query.FirstOrDefaultAsync(l => l.Id == linkId, cancellationToken);
    }

    private static void EnsureNotDeleted(LinkRecord link)
    {
        if (link.DeletedUtc is not null)
            throw new LinkConflictException("Deleted links cannot be updated.", "link_deleted");
    }

    private static void EnsureIfMatch(string? ifMatch, LinkRecord link)
    {
        var token = LinkEtag.Compute(link.RowVersion, link.UpdatedUtc, link.Id);
        LinkEtag.EnsureIfMatch(ifMatch, token);
    }

    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            throw new LinkPreconditionFailedException("The link was modified by another request.");
        }
    }

    private Task EnqueueAsync(string eventType, LinkRecord link, LinkAccessContext access, CancellationToken cancellationToken)
    {
        var envelope = new LinkEventEnvelope(
            Guid.NewGuid(),
            eventType,
            1,
            link.TenantId,
            link.EnvironmentId,
            link.Id,
            DateTime.UtcNow,
            access.TraceId,
            link.Id.ToString("D"),
            new
            {
                slug = link.Slug,
                domainId = link.DomainId,
                hasPassword = link.PasswordHash is not null,
                usageLimit = link.UsageLimit,
                usedCount = link.UsedCount,
            });
        return outbox.EnqueueAsync(eventType, JsonSerializer.Serialize(envelope, JsonOptions), cancellationToken);
    }

    private LinkSecuritySettingsDto Map(LinkRecord link) =>
        new(
            link.PasswordHash is not null,
            link.PasswordUpdatedUtc,
            link.UsageLimit,
            link.UsedCount,
            ParseAccessPolicy(link.AccessPolicyJson),
            link.RateLimitPerMinute,
            link.RateLimitDistributed,
            link.RateLimitFailOpen,
            LinkEtag.Format(LinkEtag.Compute(link.RowVersion, link.UpdatedUtc, link.Id)));

    [GeneratedRegex("^[A-Za-z]{2}$", RegexOptions.CultureInvariant)]
    private static partial Regex IsoCountryRegex();
}
