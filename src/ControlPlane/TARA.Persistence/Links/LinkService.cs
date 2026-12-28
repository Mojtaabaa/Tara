using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using TARA.Application.Abstractions;
using TARA.Common.Links;
using TARA.Contracts.Links;
using TARA.Persistence.Entities;

namespace TARA.Persistence.Links;

public sealed record LinkCreateOutcome(LinkDto Link, bool Replayed);
public sealed record LinkListQuery(
    string? Q = null,
    string? Status = null,
    Guid? DomainId = null,
    Guid? CategoryId = null,
    Guid? TagId = null,
    Guid? TenantId = null,
    DateTime? FromUtc = null,
    DateTime? ToUtc = null,
    string? SortBy = null,
    string? SortDir = null,
    int Page = 1,
    int PageSize = 20,
    Guid? ApplicationId = null,
    string? Owner = null,
    Guid? CampaignId = null);

public sealed class LinkService(
    TaraDbContext db,
    LinkTenantStore tenants,
    LinkSettingsService settings,
    IOutboxWriter outbox,
    IConfiguration configuration,
    LinkCacheService? cache = null)
{
    private Task InvalidateCacheAsync(Guid environmentId, CancellationToken cancellationToken) =>
        cache is { Enabled: true } ? cache.InvalidateEnvironmentAsync(environmentId, cancellationToken) : Task.CompletedTask;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, SemaphoreSlim> SlugLocks = new();
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, SemaphoreSlim> IdempotencyLocks = new();
    private static readonly int[] AllowedRedirects = [301, 302, 303, 307, 308];

    public async Task<PagedResult<LinkListItemDto>> ListAsync(
        LinkAccessContext access,
        LinkListQuery query,
        CancellationToken cancellationToken)
    {
        await tenants.EnsureEnvironmentAsync(access.EnvironmentId, cancellationToken);
        var page = Math.Max(1, query.Page);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);
        var now = DateTime.UtcNow;

        var q = tenants.ScopeLinks(db.Links.AsNoTracking(), access);
        if (query.TenantId.HasValue && !access.IsTenantScoped)
            q = q.Where(l => l.TenantId == query.TenantId.Value);
        if (query.DomainId.HasValue)
            q = q.Where(l => l.DomainId == query.DomainId.Value);
        if (query.CategoryId.HasValue)
            q = q.Where(l => l.CategoryId == query.CategoryId.Value);
        if (query.TagId.HasValue)
            q = q.Where(l => l.TagMappings.Any(m => m.TagId == query.TagId.Value));
        if (query.ApplicationId.HasValue)
            q = q.Where(l => l.ApplicationId == query.ApplicationId.Value);
        if (!string.IsNullOrWhiteSpace(query.Owner))
            q = q.Where(l => l.Owner == query.Owner.Trim());
        if (query.CampaignId.HasValue)
            q = q.Where(l => l.CampaignId == query.CampaignId.Value);
        if (query.FromUtc.HasValue)
            q = q.Where(l => l.CreatedUtc >= query.FromUtc.Value);
        if (query.ToUtc.HasValue)
            q = q.Where(l => l.CreatedUtc <= query.ToUtc.Value);
        if (!string.IsNullOrWhiteSpace(query.Q))
        {
            var term = query.Q.Trim();
            q = q.Where(l => l.Title.Contains(term) || l.Slug.Contains(term));
        }

        var status = (query.Status ?? "all").Trim().ToLowerInvariant();
        q = status switch
        {
            "active" => q.Where(l => l.DeletedUtc == null && l.IsEnabled &&
                                     (l.ValidUntilUtc == null || l.ValidUntilUtc > now) &&
                                     (l.ValidFromUtc == null || l.ValidFromUtc <= now)),
            "disabled" => q.Where(l => l.DeletedUtc == null && !l.IsEnabled),
            "expired" => q.Where(l => l.DeletedUtc == null && l.IsEnabled &&
                                      ((l.ValidUntilUtc != null && l.ValidUntilUtc <= now) ||
                                       (l.ValidFromUtc != null && l.ValidFromUtc > now))),
            "deleted" => q.Where(l => l.DeletedUtc != null),
            _ => q.Where(l => l.DeletedUtc == null),
        };

        var sortBy = (query.SortBy ?? "createdUtc").Trim().ToLowerInvariant();
        var desc = !string.Equals(query.SortDir, "asc", StringComparison.OrdinalIgnoreCase);
        q = (sortBy, desc) switch
        {
            ("title", true) => q.OrderByDescending(l => l.Title),
            ("title", false) => q.OrderBy(l => l.Title),
            ("updatedutc", true) => q.OrderByDescending(l => l.UpdatedUtc),
            ("updatedutc", false) => q.OrderBy(l => l.UpdatedUtc),
            ("clicks", true) => q.OrderByDescending(l => l.TotalClicks),
            ("clicks", false) => q.OrderBy(l => l.TotalClicks),
            ("expiresutc", true) => q.OrderByDescending(l => l.ValidUntilUtc),
            ("expiresutc", false) => q.OrderBy(l => l.ValidUntilUtc),
            (_, false) => q.OrderBy(l => l.CreatedUtc),
            _ => q.OrderByDescending(l => l.CreatedUtc),
        };

        var total = await q.CountAsync(cancellationToken);
        var rows = await q
            .Include(l => l.Domain)
            .Include(l => l.Destinations)
            .Include(l => l.TagMappings).ThenInclude(m => m.Tag)
            .Include(l => l.Tenant)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        var items = rows.Select(l =>
        {
            var primary = l.Destinations.FirstOrDefault(d => d.IsPrimary) ?? l.Destinations.FirstOrDefault();
            return new LinkListItemDto(
                l.Id,
                l.Title,
                BuildShortUrl(l.Domain.Host, l.Slug),
                primary?.Url ?? string.Empty,
                l.Domain.Host,
                ResolveStatus(l, now),
                l.TotalClicks,
                l.CreatedUtc,
                l.ValidUntilUtc,
                l.CreatedBy,
                l.CategoryId,
                l.TagMappings.Select(m => m.TagId).ToList(),
                l.TenantId,
                l.Tenant?.ExternalKey,
                l.ApplicationId,
                l.Owner,
                l.CampaignId);
        }).ToList();

        return new PagedResult<LinkListItemDto>(items, page, pageSize, total);
    }

    public async Task<LinkDto> GetAsync(LinkAccessContext access, Guid linkId, CancellationToken cancellationToken)
    {
        var link = await FindLinkAsync(access, linkId, cancellationToken, asNoTracking: true)
                   ?? throw new LinkNotFoundException("Link was not found.");
        return Map(link);
    }

    public async Task<LinkCreateOutcome> CreateAsync(
        LinkAccessContext access,
        CreateLinkRequest request,
        string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        await tenants.EnsureEnvironmentAsync(access.EnvironmentId, cancellationToken);
        var requestHash = ComputeRequestHash(request);
        var scope = $"{access.Actor}:POST:links";
        var key = NormalizeIdempotencyKey(idempotencyKey);
        if (key is null)
            return await CreateWithoutIdempotencyAsync(access, request, cancellationToken);

        var lockKey = $"{access.EnvironmentId:N}|{scope}|{key}";
        var gate = IdempotencyLocks.GetOrAdd(lockKey, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(cancellationToken);
        try
        {
            var existing = await db.LinkIdempotencyKeys.AsNoTracking().FirstOrDefaultAsync(
                k => k.EnvironmentId == access.EnvironmentId && k.Scope == scope && k.Key == key,
                cancellationToken);
            if (existing is not null && existing.ExpiresUtc > DateTime.UtcNow)
            {
                if (!string.Equals(existing.RequestHash, requestHash, StringComparison.Ordinal))
                    throw new LinkConflictException("Idempotency-Key was reused with a different payload.", "idempotency_conflict");
                var replayed = JsonSerializer.Deserialize<LinkDto>(existing.ResponseJson, JsonOptions)
                               ?? throw new InvalidOperationException("Stored idempotent response is invalid.");
                return new LinkCreateOutcome(replayed, true);
            }

            // A stale/expired key with the same value can be replaced.
            if (existing is not null)
            {
                var stale = await db.LinkIdempotencyKeys.FirstOrDefaultAsync(
                    k => k.Id == existing.Id, cancellationToken);
                if (stale is not null)
                {
                    db.LinkIdempotencyKeys.Remove(stale);
                    await db.SaveChangesAsync(cancellationToken);
        await InvalidateCacheAsync(access.EnvironmentId, cancellationToken);
                }
            }

            var effective = await settings.GetEffectiveAsync(access.EnvironmentId, cancellationToken);
            var created = await CreateCoreAsync(access, request, effective, cancellationToken);
            var dto = await MapSingleAsync(created, cancellationToken);

            var record = new LinkIdempotencyKeyRecord
            {
                Id = Guid.NewGuid(),
                EnvironmentId = access.EnvironmentId,
                Scope = scope,
                Key = key,
                RequestHash = requestHash,
                StatusCode = 201,
                ResponseJson = JsonSerializer.Serialize(dto, JsonOptions),
                CreatedUtc = DateTime.UtcNow,
                ExpiresUtc = DateTime.UtcNow.AddHours(24),
            };
            db.LinkIdempotencyKeys.Add(record);
            try
            {
                await db.SaveChangesAsync(cancellationToken);
        await InvalidateCacheAsync(access.EnvironmentId, cancellationToken);
            }
            catch (DbUpdateException)
            {
                db.Entry(record).State = EntityState.Detached;
                db.ChangeTracker.Clear();
                var stored = await db.LinkIdempotencyKeys.AsNoTracking().FirstOrDefaultAsync(
                    k => k.EnvironmentId == access.EnvironmentId && k.Scope == scope && k.Key == key,
                    cancellationToken);
                if (stored is not null)
                {
                    if (!string.Equals(stored.RequestHash, requestHash, StringComparison.Ordinal))
                        throw new LinkConflictException("Idempotency-Key was reused with a different payload.", "idempotency_conflict");
                    var replayed = JsonSerializer.Deserialize<LinkDto>(stored.ResponseJson, JsonOptions)!;
                    return new LinkCreateOutcome(replayed, true);
                }
            }

            return new LinkCreateOutcome(dto, false);
        }
        finally
        {
            gate.Release();
        }
    }

    private async Task<LinkCreateOutcome> CreateWithoutIdempotencyAsync(
        LinkAccessContext access,
        CreateLinkRequest request,
        CancellationToken cancellationToken)
    {
        var effective = await settings.GetEffectiveAsync(access.EnvironmentId, cancellationToken);
        var created = await CreateCoreAsync(access, request, effective, cancellationToken);
        return new LinkCreateOutcome(await MapSingleAsync(created, cancellationToken), false);
    }

    public async Task<LinkDto> UpdateAsync(
        LinkAccessContext access,
        Guid linkId,
        UpdateLinkRequest request,
        string? ifMatch,
        CancellationToken cancellationToken)
    {
        var link = await FindLinkAsync(access, linkId, cancellationToken, asNoTracking: false)
                   ?? throw new LinkNotFoundException("Link was not found.");
        var currentToken = LinkEtag.Compute(link.RowVersion, link.UpdatedUtc, link.Id);
        LinkEtag.EnsureIfMatch(ifMatch, currentToken);

        var effective = await settings.GetEffectiveAsync(access.EnvironmentId, cancellationToken);
        var now = DateTime.UtcNow;

        if (request.Title is not null)
            link.Title = NormalizeTitle(request.Title);
        if (request.Description is not null)
            link.Description = NormalizeDescription(request.Description);
        if (request.RedirectType is not null)
        {
            if (!AllowedRedirects.Contains(request.RedirectType.Value))
                throw new LinkValidationException(["RedirectType must be 301, 302, 303, 307 or 308."]);
            link.RedirectType = request.RedirectType.Value;
        }

        if (request.ClearValidFrom) link.ValidFromUtc = null;
        else if (request.ValidFromUtc is not null) link.ValidFromUtc = request.ValidFromUtc;
        if (request.ClearValidUntil) link.ValidUntilUtc = null;
        else if (request.ValidUntilUtc is not null) link.ValidUntilUtc = request.ValidUntilUtc;
        ValidateValidity(link.ValidFromUtc, link.ValidUntilUtc);

        if (request.ClearCategory) link.CategoryId = null;
        else if (request.CategoryId is not null)
        {
            await EnsureCategoryAsync(access, link.TenantId, request.CategoryId.Value, cancellationToken);
            link.CategoryId = request.CategoryId.Value;
        }

        if (request.QueryPolicy is not null)
        {
            var spec = MapPolicy(request.QueryPolicy);
            var errors = LinkQueryStringBuilder.ValidatePolicy(spec);
            if (errors.Count > 0) throw new LinkValidationException(errors);
            link.QueryPolicyJson = JsonSerializer.Serialize(request.QueryPolicy, JsonOptions);
        }

        if (request.ClearPassword)
        {
            link.PasswordHash = null;
            link.PasswordUpdatedUtc = now;
        }
        else if (request.Password is not null)
        {
            var passwordErrors = LinkPasswordHasher.ValidatePassword(request.Password);
            if (passwordErrors.Count > 0) throw new LinkValidationException(passwordErrors);
            link.PasswordHash = LinkPasswordHasher.Hash(request.Password);
            link.PasswordUpdatedUtc = now;
        }

        if (request.ClearUsageLimit)
        {
            link.UsageLimit = null;
        }
        else if (request.UsageLimit is not null)
        {
            if (request.UsageLimit is < 1 or > 1_000_000)
                throw new LinkValidationException(["UsageLimit must be between 1 and 1000000."]);
            link.UsageLimit = request.UsageLimit;
        }
        if (request.ResetUsage) link.UsedCount = 0;

        if (request.ClearAccessPolicy)
        {
            link.AccessPolicyJson = "{}";
        }
        else if (request.AccessPolicy is not null)
        {
            var normalized = LinkSecurityService.NormalizeAccessPolicy(request.AccessPolicy);
            if (normalized.Errors.Count > 0) throw new LinkValidationException(normalized.Errors);
            if (normalized.Policy is not null &&
                ((normalized.Policy.AllowedCountries is { Count: > 0 } || normalized.Policy.DeniedCountries is { Count: > 0 }) &&
                 !configuration.GetValue("Tara:Link:GeoIp:Enabled", false)))
                throw new LinkPolicyException(["GeoIP access rules require an approved GeoIP source (Tara:Link:GeoIp:Enabled=true)."]);
            if (normalized.Policy?.BlockBots == true && !configuration.GetValue("Tara:Link:BotDetection:Enabled", false))
                throw new LinkPolicyException(["Bot blocking requires Tara:Link:BotDetection:Enabled=true."]);
            link.AccessPolicyJson = JsonSerializer.Serialize(normalized.Policy, JsonOptions);
        }

        if (request.ClearRateLimit)
        {
            link.RateLimitPerMinute = null;
            link.RateLimitDistributed = false;
            link.RateLimitFailOpen = false;
        }
        else if (request.RateLimitPerMinute is not null || request.RateLimitDistributed || request.RateLimitFailOpen)
        {
            if (request.RateLimitPerMinute is < 1 or > 100_000)
                throw new LinkValidationException(["RateLimitPerMinute must be between 1 and 100000."]);
            if (request.RateLimitFailOpen && !configuration.GetValue("Tara:Link:RateLimit:AllowFailOpen", false))
            {
                throw new LinkPolicyException(
                    ["Fail-open rate limiting is disabled; only explicit low-risk policies approved by configuration may use it."]);
            }
            if (request.RateLimitPerMinute is not null)
                link.RateLimitPerMinute = request.RateLimitPerMinute;
            link.RateLimitDistributed = request.RateLimitDistributed;
            link.RateLimitFailOpen = request.RateLimitFailOpen;
        }

        var primary = await db.LinkDestinations.FirstOrDefaultAsync(
            d => d.LinkId == link.Id && d.IsPrimary,
            cancellationToken);
        var destinationUrl = request.DestinationUrl?.Trim();
        var domain = await db.LinkDomains.AsNoTracking().FirstAsync(d => d.Id == link.DomainId, cancellationToken);
        if (destinationUrl is not null)
        {
            ValidateDestination(destinationUrl, domain.Host, link.Slug, out var uri);
            await EnsureDestinationNotBlockedAsync(link.EnvironmentId, link.TenantId, uri!, cancellationToken);
            if (primary is null)
            {
                primary = new LinkDestinationRecord
                {
                    Id = Guid.NewGuid(),
                    LinkId = link.Id,
                    IsPrimary = true,
                    IsEnabled = true,
                    Weight = 100,
                    CreatedUtc = now,
                    CreatedBy = access.Actor,
                };
                db.LinkDestinations.Add(primary);
            }

            primary.Url = uri!.AbsoluteUri;
            primary.UpdatedUtc = now;
            primary.UpdatedBy = access.Actor;
        }

        if (request.TagIds is not null)
        {
            var requested = request.TagIds.Distinct().ToList();
            if (requested.Count > 20) throw new LinkValidationException(["At most 20 tags are allowed."]);
            var valid = await db.LinkTags.AsNoTracking()
                .Where(t => t.EnvironmentId == link.EnvironmentId && t.TenantId == link.TenantId && requested.Contains(t.Id))
                .Select(t => t.Id).ToListAsync(cancellationToken);
            if (valid.Count != requested.Count)
                throw new LinkValidationException(["One or more tags do not exist for this tenant."]);
            var existing = await db.LinkTagMappings.Where(m => m.LinkId == link.Id).ToListAsync(cancellationToken);
            db.LinkTagMappings.RemoveRange(existing);
            foreach (var tagId in requested)
                db.LinkTagMappings.Add(new LinkTagMappingRecord { LinkId = link.Id, TagId = tagId });
        }

        link.UpdatedUtc = now;
        link.UpdatedBy = access.Actor;

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        await InvalidateCacheAsync(access.EnvironmentId, cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            throw new LinkPreconditionFailedException("The link was modified by another request.");
        }

        await EnqueueLinkEventAsync(LinkEventTypes.Updated, link, access, cancellationToken);
        return await MapSingleAsync(link, cancellationToken);
    }

    public async Task<LinkDto> SetEnabledAsync(
        LinkAccessContext access,
        Guid linkId,
        bool enabled,
        string? ifMatch,
        CancellationToken cancellationToken)
    {
        var link = await FindLinkAsync(access, linkId, cancellationToken, asNoTracking: false)
                   ?? throw new LinkNotFoundException("Link was not found.");
        if (link.DeletedUtc is not null)
            throw new LinkConflictException("Deleted links must be restored before changing status.", "link_deleted");
        if (!string.IsNullOrWhiteSpace(ifMatch))
            LinkEtag.EnsureIfMatch(ifMatch, LinkEtag.Compute(link.RowVersion, link.UpdatedUtc, link.Id));
        link.IsEnabled = enabled;
        link.UpdatedUtc = DateTime.UtcNow;
        link.UpdatedBy = access.Actor;
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        await InvalidateCacheAsync(access.EnvironmentId, cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            throw new LinkPreconditionFailedException("The link was modified by another request.");
        }

        await EnqueueLinkEventAsync(enabled ? LinkEventTypes.Enabled : LinkEventTypes.Disabled, link, access, cancellationToken);
        return await MapSingleAsync(link, cancellationToken);
    }

    public async Task DeleteAsync(
        LinkAccessContext access,
        Guid linkId,
        string? ifMatch,
        CancellationToken cancellationToken)
    {
        var link = await FindLinkAsync(access, linkId, cancellationToken, asNoTracking: false)
                   ?? throw new LinkNotFoundException("Link was not found.");
        if (!string.IsNullOrWhiteSpace(ifMatch))
            LinkEtag.EnsureIfMatch(ifMatch, LinkEtag.Compute(link.RowVersion, link.UpdatedUtc, link.Id));
        if (link.DeletedUtc is not null)
            return;
        link.DeletedUtc = DateTime.UtcNow;
        link.DeletedBy = access.Actor;
        link.IsEnabled = false;
        link.UpdatedUtc = DateTime.UtcNow;
        link.UpdatedBy = access.Actor;
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        await InvalidateCacheAsync(access.EnvironmentId, cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            throw new LinkPreconditionFailedException("The link was modified by another request.");
        }
        await EnqueueLinkEventAsync(LinkEventTypes.Deleted, link, access, cancellationToken);
    }

    public async Task<LinkDto> RestoreAsync(LinkAccessContext access, Guid linkId, CancellationToken cancellationToken)
    {
        var query = tenants.ScopeLinks(db.Links, access);
        var link = await query.FirstOrDefaultAsync(l => l.Id == linkId, cancellationToken)
                   ?? throw new LinkNotFoundException("Link was not found.");
        if (link.DeletedUtc is null)
            throw new LinkConflictException("Link is not deleted.", "link_not_deleted");
        var retention = (await settings.GetEffectiveAsync(access.EnvironmentId, cancellationToken)).AnalyticsRawRetentionDays;
        if (link.DeletedUtc.Value < DateTime.UtcNow.AddDays(-Math.Max(retention, 30)))
            throw new LinkConflictException("Link is beyond the restore window.", "restore_window_expired");
        link.DeletedUtc = null;
        link.DeletedBy = null;
        link.IsEnabled = true;
        link.UpdatedUtc = DateTime.UtcNow;
        link.UpdatedBy = access.Actor;
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        await InvalidateCacheAsync(access.EnvironmentId, cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            throw new LinkPreconditionFailedException("The link was modified by another request.");
        }
        await EnqueueLinkEventAsync(LinkEventTypes.Restored, link, access, cancellationToken);
        return await MapSingleAsync(link, cancellationToken);
    }

    public async Task<LinkDto> QuarantineAsync(
        LinkAccessContext access,
        Guid linkId,
        string reason,
        string? ifMatch,
        CancellationToken cancellationToken)
    {
        var normalizedReason = reason?.Trim() ?? string.Empty;
        if (normalizedReason.Length is 0 or > 512 || normalizedReason.Any(char.IsControl))
            throw new LinkValidationException(["Quarantine reason must be between 1 and 512 characters."]);
        var link = await FindLinkAsync(access, linkId, cancellationToken, asNoTracking: false)
                   ?? throw new LinkNotFoundException("Link was not found.");
        if (link.DeletedUtc is not null)
            throw new LinkConflictException("Deleted links cannot be quarantined.", "link_deleted");
        if (!string.IsNullOrWhiteSpace(ifMatch))
            LinkEtag.EnsureIfMatch(ifMatch, LinkEtag.Compute(link.RowVersion, link.UpdatedUtc, link.Id));
        var now = DateTime.UtcNow;
        link.IsQuarantined = true;
        link.QuarantinedReason = normalizedReason;
        link.QuarantinedUtc = now;
        link.QuarantinedBy = access.Actor;
        link.UpdatedUtc = now;
        link.UpdatedBy = access.Actor;
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await InvalidateCacheAsync(access.EnvironmentId, cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            throw new LinkPreconditionFailedException("The link was modified by another request.");
        }
        await EnqueueModerationEventAsync("tara.link.security.quarantined", link, access, cancellationToken);
        return await MapSingleAsync(link, cancellationToken);
    }

    public async Task<LinkDto> ReleaseQuarantineAsync(
        LinkAccessContext access,
        Guid linkId,
        string? ifMatch,
        CancellationToken cancellationToken)
    {
        var link = await FindLinkAsync(access, linkId, cancellationToken, asNoTracking: false)
                   ?? throw new LinkNotFoundException("Link was not found.");
        if (link.DeletedUtc is not null)
            throw new LinkConflictException("Deleted links cannot be released.", "link_deleted");
        if (!string.IsNullOrWhiteSpace(ifMatch))
            LinkEtag.EnsureIfMatch(ifMatch, LinkEtag.Compute(link.RowVersion, link.UpdatedUtc, link.Id));
        var now = DateTime.UtcNow;
        link.IsQuarantined = false;
        link.QuarantinedReason = null;
        link.QuarantinedUtc = null;
        link.QuarantinedBy = null;
        link.UpdatedUtc = now;
        link.UpdatedBy = access.Actor;
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await InvalidateCacheAsync(access.EnvironmentId, cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            throw new LinkPreconditionFailedException("The link was modified by another request.");
        }
        await EnqueueModerationEventAsync("tara.link.security.quarantine_released", link, access, cancellationToken);
        return await MapSingleAsync(link, cancellationToken);
    }

    private async Task EnqueueModerationEventAsync(string eventType, LinkRecord link, LinkAccessContext access, CancellationToken cancellationToken)
    {
        var envelope = new LinkEventEnvelope(
            Guid.NewGuid(), eventType, 1, link.TenantId, link.EnvironmentId, link.Id, DateTime.UtcNow,
            access.TraceId, link.Id.ToString("D"),
            new { slug = link.Slug, domainId = link.DomainId, isQuarantined = link.IsQuarantined, reason = link.QuarantinedReason });
        await outbox.EnqueueAsync(eventType, JsonSerializer.Serialize(envelope, JsonOptions), cancellationToken);
    }

    private async Task EnsureDestinationNotBlockedAsync(
        Guid environmentId,
        Guid tenantId,
        Uri destination,
        CancellationToken cancellationToken)
    {
        var entries = await db.LinkBlocklistEntries.AsNoTracking()
            .Where(b => b.EnvironmentId == environmentId && b.Enabled &&
                        (b.TenantId == null || b.TenantId == tenantId))
            .Select(b => new { b.Kind, b.PatternNormalized })
            .ToListAsync(cancellationToken);
        var host = destination.Host.TrimEnd('.').ToLowerInvariant();
        foreach (var entry in entries)
        {
            if (string.Equals(entry.Kind, "Domain", StringComparison.OrdinalIgnoreCase))
            {
                if (host == entry.PatternNormalized || host.EndsWith("." + entry.PatternNormalized, StringComparison.Ordinal))
                    throw new LinkPolicyException(["Destination is blocked by environment blocklist policy."]);
            }
            else if (string.Equals(entry.Kind, "UrlPrefix", StringComparison.OrdinalIgnoreCase))
            {
                if (destination.AbsoluteUri.StartsWith(entry.PatternNormalized, StringComparison.OrdinalIgnoreCase))
                    throw new LinkPolicyException(["Destination is blocked by environment blocklist policy."]);
            }
        }
    }

    public async Task<int> PurgeAsync(LinkAccessContext access, Guid linkId, CancellationToken cancellationToken)
    {
        var link = await tenants.ScopeLinks(db.Links, access)
            .Include(l => l.Destinations)
            .Include(l => l.TagMappings)
            .FirstOrDefaultAsync(l => l.Id == linkId, cancellationToken)
            ?? throw new LinkNotFoundException("Link was not found.");
        if (link.DeletedUtc is null)
            throw new LinkConflictException("Only soft-deleted links can be purged.", "link_not_deleted");

        // Historical analytics keep the LinkId value (no FK) per D-03.
        var minAgeDays = configuration.GetValue("Tara:Link:Security:PurgeMinAgeDays", 0);
        if (minAgeDays > 0 && link.DeletedUtc.Value > DateTime.UtcNow.AddDays(-minAgeDays))
            throw new LinkConflictException("Link is still within the purge grace period.", "purge_grace_period");

        db.LinkDestinations.RemoveRange(link.Destinations);
        db.LinkTagMappings.RemoveRange(link.TagMappings);
        db.Links.Remove(link);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        await InvalidateCacheAsync(access.EnvironmentId, cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            throw new LinkPreconditionFailedException("The link was modified by another request.");
        }
        await outbox.EnqueueAsync(
            "tara.link.purged",
            JsonSerializer.Serialize(new
            {
                linkId,
                environmentId = access.EnvironmentId,
                tenantId = link.TenantId,
                purgedBy = access.Actor,
                purgedUtc = DateTime.UtcNow,
            }),
            cancellationToken);
        return 0;
    }

    public async Task<LinkDto> DuplicateAsync(
        LinkAccessContext access,
        Guid linkId,
        DuplicateLinkRequest? request,
        CancellationToken cancellationToken)
    {
        var source = await FindLinkAsync(access, linkId, cancellationToken, asNoTracking: true)
                     ?? throw new LinkNotFoundException("Link was not found.");
        if (source.DeletedUtc is not null)
            throw new LinkConflictException("Deleted links cannot be duplicated.", "link_deleted");
        var primary = source.Destinations.FirstOrDefault(d => d.IsPrimary) ?? source.Destinations.FirstOrDefault()
                      ?? throw new LinkValidationException(["Source link has no destination."]);
        var effective = await settings.GetEffectiveAsync(access.EnvironmentId, cancellationToken);
        var create = new CreateLinkRequest(
            request?.Title ?? source.Title,
            source.DomainId,
            request?.Slug,
            primary.Url,
            source.Description,
            source.RedirectType,
            source.ValidFromUtc,
            source.ValidUntilUtc,
            source.CategoryId,
            source.TagMappings.Select(m => m.TagId).ToList(),
            MapPolicyDto(ParsePolicy(source.QueryPolicyJson)),
            true,
            source.TenantId,
            UsageLimit: source.UsageLimit,
            AccessPolicy: LinkSecurityService.ParseAccessPolicy(source.AccessPolicyJson),
            RateLimitPerMinute: source.RateLimitPerMinute,
            RateLimitDistributed: source.RateLimitDistributed,
            RateLimitFailOpen: source.RateLimitFailOpen);
        var created = await CreateCoreAsync(access, create, effective, cancellationToken);
        return await MapSingleAsync(created, cancellationToken);
    }

    public async Task<BulkOperationResult> BulkSetEnabledAsync(
        LinkAccessContext access,
        BulkLinkIdsRequest request,
        bool enabled,
        CancellationToken cancellationToken)
    {
        var ids = request.LinkIds?.Distinct().ToList() ?? [];
        if (ids.Count == 0)
            throw new LinkValidationException(["At least one linkId is required."]);
        if (ids.Count > 100)
            throw new LinkValidationException(["At most 100 links can be processed in one bulk request."]);

        var query = tenants.ScopeLinks(db.Links, access).Where(l => ids.Contains(l.Id));
        var links = await query.ToListAsync(cancellationToken);
        var succeeded = new List<Guid>();
        var failed = new List<BulkOperationFailure>();
        var now = DateTime.UtcNow;
        foreach (var id in ids)
        {
            var link = links.FirstOrDefault(l => l.Id == id);
            if (link is null)
            {
                failed.Add(new BulkOperationFailure(id, "not_found", "Link was not found."));
                continue;
            }

            if (link.DeletedUtc is not null)
            {
                failed.Add(new BulkOperationFailure(id, "link_deleted", "Deleted links cannot be updated."));
                continue;
            }

            link.IsEnabled = enabled;
            link.UpdatedUtc = now;
            link.UpdatedBy = access.Actor;
            succeeded.Add(id);
            await EnqueueLinkEventAsync(enabled ? LinkEventTypes.Enabled : LinkEventTypes.Disabled, link, access, cancellationToken);
        }

        if (succeeded.Count > 0)
        {
            try
            {
                await db.SaveChangesAsync(cancellationToken);
        await InvalidateCacheAsync(access.EnvironmentId, cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                db.ChangeTracker.Clear();
                throw new LinkPreconditionFailedException("One or more links were modified by another request.");
            }
        }
        return new BulkOperationResult(succeeded, failed);
    }

    public async Task<LinkBulkCreateResult> BulkCreateAsync(
        LinkAccessContext access,
        LinkBulkCreateRequest request,
        CancellationToken cancellationToken)
    {
        var items = request.Links ?? [];
        if (items.Count == 0)
            throw new LinkValidationException(["At least one link is required."]);
        if (items.Count > 100)
            throw new LinkValidationException(["At most 100 links can be created in one request."]);

        var created = new List<LinkDto>();
        var failed = new List<BulkOperationFailure>();
        for (var index = 0; index < items.Count; index++)
        {
            try
            {
                var outcome = await CreateAsync(access, items[index], null, cancellationToken);
                created.Add(outcome.Link);
            }
            catch (LinkConflictException ex)
            {
                failed.Add(new BulkOperationFailure(Guid.Empty, ex.Code, $"Row {index + 1}: {ex.Message}"));
            }
            catch (LinkValidationException ex)
            {
                failed.Add(new BulkOperationFailure(Guid.Empty, "validation", $"Row {index + 1}: {ex.Message}"));
            }
            catch (LinkPolicyException ex)
            {
                failed.Add(new BulkOperationFailure(Guid.Empty, "policy", $"Row {index + 1}: {ex.Message}"));
            }
            catch (LinkNotFoundException ex)
            {
                failed.Add(new BulkOperationFailure(Guid.Empty, "not_found", $"Row {index + 1}: {ex.Message}"));
            }
            catch (LinkForbiddenException ex)
            {
                failed.Add(new BulkOperationFailure(Guid.Empty, "forbidden", $"Row {index + 1}: {ex.Message}"));
            }
        }

        return new LinkBulkCreateResult(created, failed);
    }

    public async Task<BulkOperationResult> BulkUpdateAsync(
        LinkAccessContext access,
        LinkBulkUpdateRequest request,
        CancellationToken cancellationToken)
    {
        var ids = request.LinkIds?.Distinct().ToList() ?? [];
        if (ids.Count == 0)
            throw new LinkValidationException(["At least one linkId is required."]);
        if (ids.Count > 100)
            throw new LinkValidationException(["At most 100 links can be processed in one bulk request."]);

        var succeeded = new List<Guid>();
        var failed = new List<BulkOperationFailure>();
        var now = DateTime.UtcNow;
        foreach (var id in ids)
        {
            db.ChangeTracker.Clear();
            var link = await tenants.ScopeLinks(db.Links, access)
                .Include(l => l.TagMappings)
                .FirstOrDefaultAsync(l => l.Id == id, cancellationToken);
            if (link is null)
            {
                failed.Add(new BulkOperationFailure(id, "not_found", "Link was not found."));
                continue;
            }
            if (link.DeletedUtc is not null)
            {
                failed.Add(new BulkOperationFailure(id, "link_deleted", "Deleted links cannot be updated."));
                continue;
            }

            if (request.ClearCategory)
            {
                link.CategoryId = null;
            }
            else if (request.CategoryId.HasValue)
            {
                var exists = await db.LinkCategories.AsNoTracking().AnyAsync(c =>
                    c.Id == request.CategoryId.Value && c.EnvironmentId == access.EnvironmentId &&
                    c.TenantId == link.TenantId && c.DeletedUtc == null, cancellationToken);
                if (!exists)
                {
                    failed.Add(new BulkOperationFailure(id, "invalid_category", "Category does not exist for this tenant."));
                    continue;
                }
                link.CategoryId = request.CategoryId.Value;
            }

            if (request.AddTagIds is not null || request.RemoveTagIds is not null)
            {
                var addIds = request.AddTagIds?.Distinct().ToList() ?? [];
                var removeIds = request.RemoveTagIds?.Distinct().ToList() ?? [];
                if (addIds.Count > 20 || removeIds.Count > 20)
                {
                    failed.Add(new BulkOperationFailure(id, "validation", "At most 20 tags may be changed per link."));
                    continue;
                }
                if (addIds.Count > 0)
                {
                    var valid = await db.LinkTags.AsNoTracking().CountAsync(t =>
                        t.EnvironmentId == access.EnvironmentId && t.TenantId == link.TenantId && addIds.Contains(t.Id),
                        cancellationToken);
                    if (valid != addIds.Count)
                    {
                        failed.Add(new BulkOperationFailure(id, "invalid_tag", "One or more tags do not exist for this tenant."));
                        continue;
                    }
                }
                var existingTagIds = link.TagMappings.Select(m => m.TagId).ToHashSet();
                foreach (var tagId in removeIds.Where(existingTagIds.Contains))
                {
                    var mapping = link.TagMappings.First(m => m.TagId == tagId);
                    db.LinkTagMappings.Remove(mapping);
                }
                foreach (var tagId in addIds.Where(t => !existingTagIds.Contains(t)))
                    db.LinkTagMappings.Add(new LinkTagMappingRecord { LinkId = link.Id, TagId = tagId });
                if (existingTagIds.Concat(addIds).Distinct().Count() > 20)
                {
                    failed.Add(new BulkOperationFailure(id, "validation", "At most 20 tags are allowed per link."));
                    db.ChangeTracker.Clear();
                    continue;
                }
            }

            if (request.IsEnabled.HasValue)
                link.IsEnabled = request.IsEnabled.Value;
            link.UpdatedUtc = now;
            link.UpdatedBy = access.Actor;
            await db.SaveChangesAsync(cancellationToken);
        await InvalidateCacheAsync(access.EnvironmentId, cancellationToken);
            await EnqueueLinkEventAsync(LinkEventTypes.Updated, link, access, cancellationToken);
            succeeded.Add(id);
        }

        return new BulkOperationResult(succeeded, failed);
    }

    public async Task<BulkOperationResult> BulkRestoreAsync(
        LinkAccessContext access,
        BulkLinkIdsRequest request,
        CancellationToken cancellationToken)
    {
        var ids = request.LinkIds?.Distinct().ToList() ?? [];
        if (ids.Count == 0)
            throw new LinkValidationException(["At least one linkId is required."]);
        if (ids.Count > 100)
            throw new LinkValidationException(["At most 100 links can be processed in one bulk request."]);

        var succeeded = new List<Guid>();
        var failed = new List<BulkOperationFailure>();
        foreach (var id in ids)
        {
            try
            {
                await RestoreAsync(access, id, cancellationToken);
                succeeded.Add(id);
            }
            catch (LinkNotFoundException ex)
            {
                failed.Add(new BulkOperationFailure(id, "not_found", ex.Message));
            }
            catch (LinkConflictException ex)
            {
                failed.Add(new BulkOperationFailure(id, ex.Code, ex.Message));
            }
        }

        return new BulkOperationResult(succeeded, failed);
    }

    private async Task<LinkRecord> CreateCoreAsync(
        LinkAccessContext access,
        CreateLinkRequest request,
        EffectiveLinkSettings effective,
        CancellationToken cancellationToken)
    {
        var title = NormalizeTitle(request.Title);
        var description = NormalizeDescription(request.Description);
        if (request.RedirectType is not (301 or 302 or 303 or 307 or 308))
            throw new LinkValidationException(["RedirectType must be 301, 302, 303, 307 or 308."]);

        LinkDomainRecord? domain;
        if (request.DomainId.HasValue)
        {
            var domainQuery = tenants.ScopeDomains(db.LinkDomains.AsNoTracking(), access);
            domain = await domainQuery.FirstOrDefaultAsync(
                d => d.Id == request.DomainId.Value && d.DeletedUtc == null,
                cancellationToken) ?? throw new LinkNotFoundException("Link domain was not found.");
        }
        else
        {
            var tenant = await tenants.ResolveForRequestAsync(access.EnvironmentId, access, request.TenantId, cancellationToken);
            var domainQuery = tenants.ScopeDomains(db.LinkDomains.AsNoTracking(), access)
                .Where(d => d.TenantId == tenant.Id && d.DeletedUtc == null);
            domain = await domainQuery
                .OrderByDescending(d => d.IsDefaultForTenant)
                .ThenByDescending(d => d.IsDefault)
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw new LinkValidationException(["No domain is configured; provide domainId."]);
        }

        if (request.TenantId.HasValue && request.TenantId.Value != domain.TenantId)
        {
            if (access.IsTenantScoped)
                throw new LinkForbiddenException("Cross-tenant operation is not allowed.");
            throw new LinkValidationException(["Domain belongs to a different tenant."]);
        }

        if (access.IsTenantScoped && domain.TenantId != access.TenantId)
            throw new LinkNotFoundException("Link domain was not found.");
        if (domain.VerificationStatus != "Verified")
            throw new LinkPolicyException(["Link domain ownership is not verified."]);
        if (!domain.Enabled)
            throw new LinkPolicyException(["Link domain is disabled."]);

        if (request.CategoryId.HasValue)
            await EnsureCategoryAsync(access, domain.TenantId, request.CategoryId.Value, cancellationToken);

        var now = DateTime.UtcNow;
        DateTime? from = request.ValidFromUtc;
        DateTime? until = request.ValidUntilUtc;
        ValidateValidity(from, until);

        var policyDto = request.QueryPolicy ?? new LinkQueryPolicyDto();
        var policySpec = MapPolicy(policyDto);
        var policyErrors = LinkQueryStringBuilder.ValidatePolicy(policySpec);
        if (policyErrors.Count > 0) throw new LinkValidationException(policyErrors);

        if (request.Password is not null)
        {
            var passwordErrors = LinkPasswordHasher.ValidatePassword(request.Password);
            if (passwordErrors.Count > 0) throw new LinkValidationException(passwordErrors);
        }
        if (request.UsageLimit is < 1 or > 1_000_000)
            throw new LinkValidationException(["UsageLimit must be between 1 and 1000000."]);
        if (request.RateLimitPerMinute is < 1 or > 100_000)
            throw new LinkValidationException(["RateLimitPerMinute must be between 1 and 100000."]);
        if (request.RateLimitFailOpen && !configuration.GetValue("Tara:Link:RateLimit:AllowFailOpen", false))
        {
            throw new LinkPolicyException(
                ["Fail-open rate limiting is disabled; only explicit low-risk policies approved by configuration may use it."]);
        }
        var accessPolicy = LinkSecurityService.NormalizeAccessPolicy(request.AccessPolicy);
        if (accessPolicy.Errors.Count > 0) throw new LinkValidationException(accessPolicy.Errors);
        if (accessPolicy.Policy is not null &&
            ((accessPolicy.Policy.AllowedCountries is { Count: > 0 } || accessPolicy.Policy.DeniedCountries is { Count: > 0 }) &&
             !configuration.GetValue("Tara:Link:GeoIp:Enabled", false)))
            throw new LinkPolicyException(["GeoIP access rules require an approved GeoIP source (Tara:Link:GeoIp:Enabled=true)."]);
        if (accessPolicy.Policy?.BlockBots == true && !configuration.GetValue("Tara:Link:BotDetection:Enabled", false))
            throw new LinkPolicyException(["Bot blocking requires Tara:Link:BotDetection:Enabled=true."]);

        var slugRequested = request.Slug?.Trim();
        string slug;
        var custom = !string.IsNullOrEmpty(slugRequested);
        if (custom)
        {
            if (!LinkSlugRules.TryValidateCustom(
                    slugRequested,
                    LinkSlugRules.CustomMinLength,
                    LinkSlugRules.CustomMaxLength,
                    effective.ReservedSlugs,
                    out slug,
                    out var slugErrors))
                throw new LinkValidationException(slugErrors);

            ValidateDestination(request.DestinationUrl, domain.Host, slug, out _);
        }
        else
        {
            slug = LinkSlugRules.Generate(effective.SlugDefaultLength);
            // Validate destination before slug generation; self-loop checked after slug chosen below.
            ValidateDestination(request.DestinationUrl, domain.Host, "__generated__", out _);
        }

        Uri? destination = null;
        try
        {
            ValidateDestination(request.DestinationUrl, domain.Host, slug, out destination);
        }
        catch (LinkValidationException) when (!custom)
        {
            // Retry with a new generated slug in case it matched a self-loop (extremely unlikely).
            slug = LinkSlugRules.Generate(effective.SlugDefaultLength);
            ValidateDestination(request.DestinationUrl, domain.Host, slug, out destination);
        }

        await EnsureDestinationNotBlockedAsync(access.EnvironmentId, domain.TenantId, destination!, cancellationToken);

        var requestedTags = request.TagIds?.Distinct().ToList() ?? [];
        if (requestedTags.Count > 20) throw new LinkValidationException(["At most 20 tags are allowed."]);
        if (requestedTags.Count > 0)
        {
            var validTags = await db.LinkTags.AsNoTracking()
                .Where(t => t.EnvironmentId == access.EnvironmentId && t.TenantId == domain.TenantId && requestedTags.Contains(t.Id))
                .Select(t => t.Id).ToListAsync(cancellationToken);
            if (validTags.Count != requestedTags.Count)
                throw new LinkValidationException(["One or more tags do not exist for this tenant."]);
        }

        var maxAttempts = custom ? 1 : 5;
        for (var attempt = 0; attempt < maxAttempts; attempt++)
        {
            var lockKey = $"{domain.Id:N}:{slug}";
            var gate = SlugLocks.GetOrAdd(lockKey, _ => new SemaphoreSlim(1, 1));
            await gate.WaitAsync(cancellationToken);
            try
            {
                if (await db.Links.AnyAsync(l => l.DomainId == domain.Id && l.Slug == slug, cancellationToken))
                {
                    if (custom)
                        throw new LinkConflictException("Slug already exists on this domain.", "slug_conflict");
                    slug = LinkSlugRules.Generate(effective.SlugDefaultLength);
                    ValidateDestination(request.DestinationUrl, domain.Host, slug, out destination);
                    continue;
                }

                var link = new LinkRecord
                {
                    Id = Guid.NewGuid(),
                    EnvironmentId = access.EnvironmentId,
                    TenantId = domain.TenantId,
                    DomainId = domain.Id,
                    Slug = slug,
                    Title = title,
                    Description = description,
                    CategoryId = request.CategoryId,
                    RedirectType = request.RedirectType,
                    IsPermanent = request.RedirectType is 301 or 308,
                    IsEnabled = request.IsEnabled ?? true,
                    ValidFromUtc = from,
                    ValidUntilUtc = until,
                    QueryPolicyJson = JsonSerializer.Serialize(policyDto, JsonOptions),
                    PasswordHash = request.Password is null ? null : LinkPasswordHasher.Hash(request.Password),
                    PasswordUpdatedUtc = request.Password is null ? null : now,
                    UsageLimit = request.UsageLimit,
                    AccessPolicyJson = JsonSerializer.Serialize(accessPolicy.Policy ?? new LinkAccessPolicyDto(), JsonOptions),
                    RateLimitPerMinute = request.RateLimitPerMinute,
                    RateLimitDistributed = request.RateLimitDistributed,
                    RateLimitFailOpen = request.RateLimitFailOpen,
                    CreatedUtc = now,
                    CreatedBy = access.Actor,
                    UpdatedUtc = now,
                    UpdatedBy = access.Actor,
                };
                link.Destinations.Add(new LinkDestinationRecord
                {
                    Id = Guid.NewGuid(),
                    LinkId = link.Id,
                    Url = destination!.AbsoluteUri,
                    Name = "Primary",
                    Label = "Primary",
                    IsPrimary = true,
                    IsDefault = true,
                    IsEnabled = true,
                    Priority = 0,
                    Weight = 100,
                    CreatedUtc = now,
                    CreatedBy = access.Actor,
                    UpdatedUtc = now,
                    UpdatedBy = access.Actor,
                });
                foreach (var tagId in requestedTags)
                    link.TagMappings.Add(new LinkTagMappingRecord { LinkId = link.Id, TagId = tagId });

                db.Links.Add(link);
                try
                {
                    await db.SaveChangesAsync(cancellationToken);
        await InvalidateCacheAsync(access.EnvironmentId, cancellationToken);
                    await EnqueueLinkEventAsync(LinkEventTypes.Created, link, access, cancellationToken);
                    return await ReloadAsync(link.Id, cancellationToken);
                }
                catch (DbUpdateException) when (!custom && attempt < maxAttempts - 1)
                {
                    DetachLink(link);
                    db.ChangeTracker.Clear();
                    slug = LinkSlugRules.Generate(effective.SlugDefaultLength);
                    ValidateDestination(request.DestinationUrl, domain.Host, slug, out destination);
                }
                catch (DbUpdateException)
                {
                    DetachLink(link);
                    db.ChangeTracker.Clear();
                    throw new LinkConflictException("Slug already exists on this domain.", "slug_conflict");
                }
            }
            finally
            {
                gate.Release();
            }
        }

        throw new LinkConflictException("Could not allocate a unique slug.", "slug_collision");
    }

    private async Task<LinkRecord> ReloadAsync(Guid linkId, CancellationToken cancellationToken)
    {
        return await db.Links.AsNoTracking()
                   .Include(l => l.Domain)
                   .Include(l => l.Destinations)
                   .Include(l => l.Category)
                   .Include(l => l.TagMappings).ThenInclude(m => m.Tag)
                   .Include(l => l.Tenant)
                   .FirstAsync(l => l.Id == linkId, cancellationToken);
    }

    private void DetachLink(LinkRecord link)
    {
        foreach (var destination in link.Destinations)
            db.Entry(destination).State = EntityState.Detached;
        foreach (var mapping in link.TagMappings)
            db.Entry(mapping).State = EntityState.Detached;
        db.Entry(link).State = EntityState.Detached;
    }

    private async Task<LinkRecord?> FindLinkAsync(
        LinkAccessContext access,
        Guid linkId,
        CancellationToken cancellationToken,
        bool asNoTracking)
    {
        await tenants.EnsureEnvironmentAsync(access.EnvironmentId, cancellationToken);
        var query = tenants.ScopeLinks(db.Links, access);
        if (asNoTracking)
            query = query.AsNoTracking();
        return await query
            .Include(l => l.Domain)
            .Include(l => l.Destinations)
            .Include(l => l.Category)
            .Include(l => l.TagMappings).ThenInclude(m => m.Tag)
            .Include(l => l.Tenant)
            .FirstOrDefaultAsync(l => l.Id == linkId, cancellationToken);
    }

    private async Task EnsureCategoryAsync(
        LinkAccessContext access,
        Guid tenantId,
        Guid categoryId,
        CancellationToken cancellationToken)
    {
        var exists = await db.LinkCategories.AsNoTracking().AnyAsync(c =>
            c.Id == categoryId && c.EnvironmentId == access.EnvironmentId && c.TenantId == tenantId &&
            c.DeletedUtc == null, cancellationToken);
        if (!exists)
            throw new LinkValidationException(["Category does not exist for this tenant."]);
    }

    private async Task EnqueueLinkEventAsync(
        string eventType,
        LinkRecord link,
        LinkAccessContext access,
        CancellationToken cancellationToken)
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
            new { slug = link.Slug, domainId = link.DomainId, isEnabled = link.IsEnabled });
        await outbox.EnqueueAsync(eventType, JsonSerializer.Serialize(envelope, JsonOptions), cancellationToken);
    }

    private async Task<LinkDto> MapSingleAsync(LinkRecord link, CancellationToken cancellationToken)
    {
        var fresh = await ReloadAsync(link.Id, cancellationToken);
        return Map(fresh);
    }

    private LinkDto Map(LinkRecord link)
    {
        var primary = link.Destinations.FirstOrDefault(d => d.IsPrimary) ?? link.Destinations.FirstOrDefault();
        return new LinkDto(
            link.Id,
            link.EnvironmentId,
            link.TenantId,
            link.Tenant?.ExternalKey,
            link.DomainId,
            link.Domain.Host,
            link.Slug,
            BuildShortUrl(link.Domain.Host, link.Slug),
            link.Title,
            link.Description,
            primary?.Url ?? string.Empty,
            link.RedirectType,
            ResolveStatus(link, DateTime.UtcNow),
            link.IsEnabled,
            link.IsPermanent,
            link.ValidFromUtc,
            link.ValidUntilUtc,
            link.CategoryId,
            link.Category?.Name,
            link.TagMappings.Select(m => new LinkTagDto(m.Tag.Id, m.Tag.EnvironmentId, m.Tag.TenantId, m.Tag.Name, m.Tag.Color)).ToList(),
            MapPolicyDto(ParsePolicy(link.QueryPolicyJson)),
            link.TotalClicks,
            link.CreatedUtc,
            link.CreatedBy,
            link.UpdatedUtc,
            link.UpdatedBy,
            link.DeletedUtc,
            LinkEtag.Format(LinkEtag.Compute(link.RowVersion, link.UpdatedUtc, link.Id)),
            link.PasswordHash is not null,
            link.PasswordUpdatedUtc,
            link.UsageLimit,
            link.UsedCount,
            LinkSecurityService.ParseAccessPolicy(link.AccessPolicyJson),
            link.RateLimitPerMinute,
            link.RateLimitDistributed,
            link.RateLimitFailOpen,
            link.IsQuarantined,
            link.QuarantinedReason,
            link.ApplicationId,
            link.Owner,
            link.CampaignId);
    }

    private string BuildShortUrl(string host, string slug)
    {
        var scheme = configuration["Tara:Link:PublicScheme"] ?? "https";
        return $"{scheme}://{host}/{slug}";
    }

    private static string ResolveStatus(LinkRecord link, DateTime now)
    {
        if (link.DeletedUtc is not null) return "Deleted";
        if (link.IsQuarantined) return "Quarantined";
        if (!link.IsEnabled) return "Disabled";
        if (link.ValidUntilUtc is not null && link.ValidUntilUtc <= now) return "Expired";
        if (link.ValidFromUtc is not null && link.ValidFromUtc > now) return "Scheduled";
        return "Active";
    }

    private static void ValidateValidity(DateTime? from, DateTime? until)
    {
        if (from.HasValue && until.HasValue && until <= from)
            throw new LinkValidationException(["ValidUntilUtc must be greater than ValidFromUtc."]);
    }

    private static void ValidateDestination(string? url, string host, string slug, out Uri? uri)
    {
        if (!LinkUrlRules.TryValidateDestinationUrl(url, out uri, out var errors))
            throw new LinkValidationException(errors);
        if (uri is not null && LinkUrlRules.IsRedirectToSelf(uri, host, slug))
            throw new LinkValidationException(["Destination must not point to the short link itself."]);
    }

    private static string NormalizeTitle(string? title)
    {
        var value = title?.Trim() ?? string.Empty;
        if (value.Length is 0 or > 256 || value.Any(char.IsControl))
            throw new LinkValidationException(["Title must be between 1 and 256 characters."]);
        return value;
    }

    private static string? NormalizeDescription(string? description)
    {
        if (string.IsNullOrWhiteSpace(description)) return null;
        var value = description.Trim();
        if (value.Length > 2000 || value.Any(c => c is < (char)0x20 and not '\n' and not '\r' and not '\t'))
            throw new LinkValidationException(["Description must be at most 2000 characters."]);
        return value;
    }

    private static string? NormalizeIdempotencyKey(string? key)
    {
        if (string.IsNullOrWhiteSpace(key)) return null;
        var trimmed = key.Trim();
        if (trimmed.Length is < 8 or > 128)
            throw new LinkValidationException(["Idempotency-Key must be between 8 and 128 characters."]);
        return trimmed;
    }

    private static string ComputeRequestHash<T>(T request)
    {
        object normalized = request!;
        if (request is CreateLinkRequest create && create.Password is not null)
            normalized = create with { Password = "[set]" };
        var json = JsonSerializer.Serialize(normalized, JsonOptions);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json))).ToLowerInvariant();
    }

    public static LinkQueryPolicySpec MapPolicy(LinkQueryPolicyDto? dto)
    {
        dto ??= new LinkQueryPolicyDto();
        var fixedParams = dto.FixedParams?.ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal)
                          ?? new Dictionary<string, string>(StringComparer.Ordinal);
        return new LinkQueryPolicySpec
        {
            Mode = LinkQueryModes.Normalize(dto.Mode),
            AllowedParams = (dto.AllowedParams ?? []).ToList(),
            FixedParams = fixedParams,
            Utm = dto.Utm is null ? null : new LinkUtmSpec
            {
                Source = dto.Utm.Source,
                Medium = dto.Utm.Medium,
                Campaign = dto.Utm.Campaign,
                Term = dto.Utm.Term,
                Content = dto.Utm.Content,
                Override = dto.Utm.Override,
            },
        };
    }

    public static LinkQueryPolicyDto MapPolicyDto(LinkQueryPolicySpec spec) =>
        new(
            spec.Mode,
            spec.AllowedParams.Count == 0 ? null : spec.AllowedParams,
            spec.FixedParams.Count == 0 ? null : new Dictionary<string, string>(spec.FixedParams),
            spec.Utm is null ? null : new LinkUtmDto(
                spec.Utm.Source, spec.Utm.Medium, spec.Utm.Campaign, spec.Utm.Term, spec.Utm.Content, spec.Utm.Override));

    public static LinkQueryPolicySpec ParsePolicy(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new LinkQueryPolicySpec();
        try
        {
            var dto = JsonSerializer.Deserialize<LinkQueryPolicyDto>(json, JsonOptions);
            return MapPolicy(dto);
        }
        catch (JsonException)
        {
            return new LinkQueryPolicySpec();
        }
    }
}

