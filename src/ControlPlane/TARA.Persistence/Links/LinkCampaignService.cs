using TARA.Common.Links;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using TARA.Contracts.Links;
using TARA.Persistence.Entities;

namespace TARA.Persistence.Links;

public sealed class LinkCampaignService(
    TaraDbContext db,
    LinkTenantStore tenants,
    LinkEventPublisher events,
    IConfiguration configuration)
{
    private static readonly string[] UtmKeys = ["utm_source", "utm_medium", "utm_campaign", "utm_term", "utm_content"];
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static string CurrentEtag(LinkCampaignRecord row) =>
        LinkEtag.Format(LinkEtag.Compute(row.RowVersion, row.UpdatedUtc, row.Id));

    public async Task<IReadOnlyList<LinkCampaignDto>> ListAsync(LinkAccessContext access, string? status, CancellationToken cancellationToken)
    {
        await tenants.EnsureEnvironmentAsync(access.EnvironmentId, cancellationToken);
        var query = db.LinkCampaigns.AsNoTracking().Where(c => c.EnvironmentId == access.EnvironmentId);
        if (access.IsTenantScoped) query = query.Where(c => c.TenantId == access.TenantId);
        if (!string.IsNullOrWhiteSpace(status)) query = query.Where(c => c.Status == status);
        var rows = await query.OrderByDescending(c => c.CreatedUtc).ToListAsync(cancellationToken);
        return rows.Select(Map).ToList();
    }

    public async Task<LinkCampaignDto> GetAsync(LinkAccessContext access, Guid id, CancellationToken cancellationToken)
    {
        var row = await FindAsync(access, id, tracking: false, cancellationToken);
        return Map(row);
    }

    public async Task<LinkCampaignDto> CreateAsync(LinkAccessContext access, SaveLinkCampaignRequest request, CancellationToken cancellationToken)
    {
        await tenants.EnsureEnvironmentAsync(access.EnvironmentId, cancellationToken);
        var tenant = access.IsTenantScoped
            ? await db.Tenants.AsNoTracking().FirstAsync(t => t.Id == access.TenantId && t.EnvironmentId == access.EnvironmentId, cancellationToken)
            : await tenants.GetOrCreateDefaultTenantAsync(access.EnvironmentId, cancellationToken);
        var normalized = ValidateRequest(request);
        if (normalized.ApplicationId.HasValue)
        {
            var appOk = await db.LinkApplications.AsNoTracking().AnyAsync(a =>
                a.Id == normalized.ApplicationId.Value && a.EnvironmentId == access.EnvironmentId && a.TenantId == tenant.Id, cancellationToken);
            if (!appOk) throw new LinkValidationException(["Application was not found for this tenant."]);
        }
        var now = DateTime.UtcNow;
        var row = new LinkCampaignRecord
        {
            Id = Guid.NewGuid(), EnvironmentId = access.EnvironmentId, TenantId = tenant.Id, ApplicationId = normalized.ApplicationId,
            Name = normalized.Name, Description = normalized.Description, Owner = normalized.Owner ?? access.Actor,
            Status = "Draft", StartUtc = normalized.StartUtc, EndUtc = normalized.EndUtc,
            TagsJson = LinkEnterpriseJson.Serialize(normalized.Tags), GoalsJson = LinkEnterpriseJson.Serialize(normalized.Goals),
            DefaultUtmJson = LinkEnterpriseJson.Serialize(normalized.DefaultUtm),
            CreatedUtc = now, CreatedBy = access.Actor, UpdatedUtc = now, UpdatedBy = access.Actor,
        };
        db.LinkCampaigns.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        await events.PublishAccessAsync(access, "tara.link.campaign.created", row.TenantId, null,
            new { campaignId = row.Id, name = row.Name, status = row.Status }, cancellationToken);
        return Map(row);
    }

    public async Task<LinkCampaignDto> UpdateAsync(LinkAccessContext access, Guid id, SaveLinkCampaignRequest request, string? ifMatch, CancellationToken cancellationToken)
    {
        var row = await FindAsync(access, id, tracking: true, cancellationToken);
        LinkEtag.EnsureIfMatch(ifMatch, CurrentEtag(row));
        if (row.Status == "Archived") throw new LinkConflictException("Archived campaigns cannot be edited.", "campaign_archived");
        var normalized = ValidateRequest(request);
        if (normalized.ApplicationId.HasValue)
        {
            var appOk = await db.LinkApplications.AsNoTracking().AnyAsync(a =>
                a.Id == normalized.ApplicationId.Value && a.EnvironmentId == row.EnvironmentId && a.TenantId == row.TenantId, cancellationToken);
            if (!appOk) throw new LinkValidationException(["Application was not found for this tenant."]);
        }
        row.Name = normalized.Name;
        row.Description = normalized.Description;
        row.Owner = normalized.Owner ?? row.Owner;
        row.ApplicationId = normalized.ApplicationId;
        row.StartUtc = normalized.StartUtc;
        row.EndUtc = normalized.EndUtc;
        row.TagsJson = LinkEnterpriseJson.Serialize(normalized.Tags);
        row.GoalsJson = LinkEnterpriseJson.Serialize(normalized.Goals);
        row.DefaultUtmJson = LinkEnterpriseJson.Serialize(normalized.DefaultUtm);
        row.UpdatedUtc = DateTime.UtcNow;
        row.UpdatedBy = access.Actor;
        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            throw new LinkPreconditionFailedException("The campaign was modified by another request.");
        }
        return await GetAsync(access, id, cancellationToken);
    }

    public async Task<LinkCampaignDto> DuplicateAsync(LinkAccessContext access, Guid id, CancellationToken cancellationToken)
    {
        var source = await FindAsync(access, id, tracking: false, cancellationToken);
        var now = DateTime.UtcNow;
        var copy = new LinkCampaignRecord
        {
            Id = Guid.NewGuid(), EnvironmentId = source.EnvironmentId, TenantId = source.TenantId, ApplicationId = source.ApplicationId,
            Name = source.Name.Length > 110 ? source.Name[..110] + " (copy)" : source.Name + " (copy)",
            Description = source.Description, Owner = access.Actor, Status = "Draft", StartUtc = null, EndUtc = null,
            TagsJson = source.TagsJson, GoalsJson = source.GoalsJson, DefaultUtmJson = source.DefaultUtmJson,
            CreatedUtc = now, CreatedBy = access.Actor, UpdatedUtc = now, UpdatedBy = access.Actor,
        };
        db.LinkCampaigns.Add(copy);
        await db.SaveChangesAsync(cancellationToken);
        await events.PublishAccessAsync(access, "tara.link.campaign.duplicated", copy.TenantId, null,
            new { campaignId = copy.Id, sourceCampaignId = source.Id }, cancellationToken);
        return await GetAsync(access, copy.Id, cancellationToken);
    }

    public async Task<LinkCampaignDto> ChangeStatusAsync(LinkAccessContext access, Guid id, string action, string? ifMatch, CancellationToken cancellationToken)
    {
        var row = await FindAsync(access, id, tracking: true, cancellationToken);
        LinkEtag.EnsureIfMatch(ifMatch, CurrentEtag(row));
        var now = DateTime.UtcNow;
        switch (action.Trim().ToLowerInvariant())
        {
            case "schedule":
                if (row.Status is not ("Draft" or "Paused")) throw new LinkConflictException("Only Draft or Paused campaigns can be scheduled.", "invalid_campaign_transition");
                if (row.StartUtc is null || row.StartUtc <= now) throw new LinkValidationException(["Schedule requires a future StartUtc."]);
                row.Status = "Scheduled";
                break;
            case "activate":
                if (row.Status is not ("Draft" or "Scheduled" or "Paused")) throw new LinkConflictException("Campaign cannot be activated from its state.", "invalid_campaign_transition");
                if (row.EndUtc.HasValue && row.EndUtc <= now) throw new LinkValidationException(["Campaign end date has passed."]);
                if (row.StartUtc.HasValue && row.StartUtc > now) throw new LinkValidationException(["Campaign start date is in the future; use schedule."]);
                row.Status = "Active";
                break;
            case "pause":
                if (row.Status is not ("Active" or "Scheduled")) throw new LinkConflictException("Only Active or Scheduled campaigns can be paused.", "invalid_campaign_transition");
                row.Status = "Paused";
                break;
            case "complete":
                if (row.Status is not ("Active" or "Paused" or "Scheduled")) throw new LinkConflictException("Campaign cannot be completed from its state.", "invalid_campaign_transition");
                row.Status = "Completed";
                break;
            case "archive":
                if (row.Status is not ("Completed" or "Paused" or "Draft")) throw new LinkConflictException("Only Completed, Paused or Draft campaigns can be archived.", "invalid_campaign_transition");
                row.Status = "Archived";
                break;
            default:
                throw new LinkValidationException(["Action must be schedule, activate, pause, complete or archive."]);
        }
        row.UpdatedUtc = now;
        row.UpdatedBy = access.Actor;
        await db.SaveChangesAsync(cancellationToken);
        if (row.Status == "Active")
            await events.PublishAccessAsync(access, LinkEventCatalog.CampaignStarted, row.TenantId, null,
                new { campaignId = row.Id, name = row.Name, startUtc = row.StartUtc, endUtc = row.EndUtc }, cancellationToken);
        if (row.Status == "Completed")
            await events.PublishAccessAsync(access, LinkEventCatalog.CampaignEnded, row.TenantId, null,
                new { campaignId = row.Id, name = row.Name }, cancellationToken);
        await events.PublishAccessAsync(access, "tara.link.campaign.status_changed", row.TenantId, null,
            new { campaignId = row.Id, status = row.Status }, cancellationToken);
        return await GetAsync(access, id, cancellationToken);
    }

    public async Task<IReadOnlyList<LinkCampaignLinkDto>> AttachLinksAsync(
        LinkAccessContext access, Guid campaignId, AttachCampaignLinksRequest request, CancellationToken cancellationToken)
    {
        var campaign = await FindAsync(access, campaignId, tracking: false, cancellationToken);
        if (campaign.Status == "Archived") throw new LinkConflictException("Archived campaigns cannot be edited.", "campaign_archived");
        var ids = (request.LinkIds ?? []).Distinct().ToList();
        if (ids.Count is 0 or > 200) throw new LinkValidationException(["Between 1 and 200 link ids are required."]);
        var links = await tenants.ScopeLinks(db.Links, access).Where(l => ids.Contains(l.Id) && l.DeletedUtc == null && l.EnvironmentId == campaign.EnvironmentId).ToListAsync(cancellationToken);
        if (links.Count != ids.Count) throw new LinkNotFoundException("One or more links were not found in the accessible scope.");
        if (links.Any(l => l.TenantId != campaign.TenantId)) throw new LinkForbiddenException("All attached links must belong to the campaign tenant.");
        var utm = LinkEnterpriseJson.Deserialize<LinkUtmParametersDto>(campaign.DefaultUtmJson, new LinkUtmParametersDto());
        foreach (var link in links)
        {
            link.CampaignId = campaign.Id;
            link.UpdatedUtc = DateTime.UtcNow;
            link.UpdatedBy = access.Actor;
            if (request.ApplyDefaultUtm) ApplyUtmToLink(link, utm, preserveExisting: true);
        }
        await db.SaveChangesAsync(cancellationToken);
        await events.PublishAccessAsync(access, "tara.link.campaign.links_attached", campaign.TenantId, null,
            new { campaignId = campaign.Id, linkIds = ids }, cancellationToken);
        return await ListLinksAsync(access, campaignId, cancellationToken);
    }

    public async Task DetachLinkAsync(LinkAccessContext access, Guid campaignId, Guid linkId, CancellationToken cancellationToken)
    {
        var campaign = await FindAsync(access, campaignId, tracking: false, cancellationToken);
        var link = await tenants.ScopeLinks(db.Links, access).FirstOrDefaultAsync(l => l.Id == linkId, cancellationToken)
            ?? throw new LinkNotFoundException("Link was not found.");
        if (link.CampaignId != campaign.Id) throw new LinkNotFoundException("Link is not attached to this campaign.");
        link.CampaignId = null;
        link.UpdatedUtc = DateTime.UtcNow;
        link.UpdatedBy = access.Actor;
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<LinkCampaignLinkDto>> ListLinksAsync(LinkAccessContext access, Guid campaignId, CancellationToken cancellationToken)
    {
        await FindAsync(access, campaignId, tracking: false, cancellationToken);
        var links = await tenants.ScopeLinks(db.Links.AsNoTracking(), access)
            .Where(l => l.CampaignId == campaignId && l.DeletedUtc == null)
            .Include(l => l.Domain).Include(l => l.Destinations)
            .OrderByDescending(l => l.CreatedUtc).ToListAsync(cancellationToken);
        return links.Select(l => new LinkCampaignLinkDto(
            l.Id, l.Title, $"{l.Domain.Host}/{l.Slug}", l.ValidUntilUtc, LinkStatus(l))).ToList();
    }

    public async Task<int> ApplyDefaultUtmAsync(LinkAccessContext access, Guid campaignId, CancellationToken cancellationToken)
    {
        var campaign = await FindAsync(access, campaignId, tracking: false, cancellationToken);
        var links = await tenants.ScopeLinks(db.Links, access)
            .Where(l => l.CampaignId == campaignId && l.DeletedUtc == null).ToListAsync(cancellationToken);
        var utm = LinkEnterpriseJson.Deserialize<LinkUtmParametersDto>(campaign.DefaultUtmJson, new LinkUtmParametersDto());
        foreach (var link in links)
        {
            ApplyUtmToLink(link, utm, preserveExisting: true);
            link.UpdatedUtc = DateTime.UtcNow;
            link.UpdatedBy = access.Actor;
        }
        await db.SaveChangesAsync(cancellationToken);
        return links.Count;
    }

    public static void ApplyUtmToLink(LinkRecord link, LinkUtmParametersDto utm, bool preserveExisting)
    {
        var current = LinkService.MapPolicyDto(LinkService.ParsePolicy(link.QueryPolicyJson));
        var existingUtm = current.Utm;
        var merged = new LinkUtmDto(
            existingUtm?.Source ?? utm.Source,
            existingUtm?.Medium ?? utm.Medium,
            existingUtm?.Campaign ?? utm.Campaign,
            existingUtm?.Term ?? utm.Term,
            existingUtm?.Content ?? utm.Content,
            existingUtm?.Override ?? utm.Override);
        if (!preserveExisting && utm.Override)
            merged = new LinkUtmDto(utm.Source, utm.Medium, utm.Campaign, utm.Term, utm.Content, true);
        var next = current with { Utm = merged };
        var spec = LinkService.MapPolicy(next);
        var errors = LinkQueryStringBuilder.ValidatePolicy(spec);
        if (errors.Count > 0) throw new LinkValidationException(errors);
        link.QueryPolicyJson = JsonSerializer.Serialize(next, JsonOptions);
    }

    public static LinkUtmPreviewResult PreviewUtm(LinkUtmPreviewRequest request)
    {
        if (!Uri.TryCreate(request.BaseUrl?.Trim(), UriKind.Absolute, out var uri) ||
            !(uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps) || !string.IsNullOrEmpty(uri.UserInfo))
            throw new LinkValidationException(["BaseUrl must be an absolute http/https URL without userinfo."]);
        var values = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase)
        {
            ["utm_source"] = request.Utm.Source, ["utm_medium"] = request.Utm.Medium, ["utm_campaign"] = request.Utm.Campaign,
            ["utm_term"] = request.Utm.Term, ["utm_content"] = request.Utm.Content,
        };
        var query = new List<KeyValuePair<string, string>>();
        foreach (var pair in ParseQuery(uri.Query))
            query.Add(new(pair.Key, pair.Value));
        if (request.ExistingQuery is not null)
        {
            foreach (var pair in request.ExistingQuery)
            {
                if (!query.Any(q => string.Equals(q.Key, pair.Key, StringComparison.OrdinalIgnoreCase)))
                    query.Add(new(pair.Key, pair.Value));
            }
        }
        var applied = new List<string>();
        var conflicts = new List<string>();
        foreach (var key in UtmKeys)
        {
            var value = values[key];
            if (string.IsNullOrWhiteSpace(value)) continue;
            if (value.Length > 256 || value.Any(char.IsControl))
                throw new LinkValidationException([$"{key} is invalid."]);
            var index = query.FindIndex(q => string.Equals(q.Key, key, StringComparison.OrdinalIgnoreCase));
            if (index >= 0)
            {
                if (request.PreserveExisting && !request.Utm.Override)
                {
                    conflicts.Add(key);
                    continue;
                }
                conflicts.Add(key);
                query[index] = new(key, value.Trim());
                applied.Add(key);
            }
            else
            {
                query.Add(new(key, value.Trim()));
                applied.Add(key);
            }
        }
        var queryString = string.Join("&", query.Select(p =>
            $"{Uri.EscapeDataString(p.Key)}={Uri.EscapeDataString(p.Value)}"));
        var builder = new UriBuilder(uri) { Query = queryString };
        return new LinkUtmPreviewResult(builder.Uri.AbsoluteUri, applied, conflicts);
    }

    public Task<(LinkGoalConversionDto Conversion, bool Replayed)> RecordConversionAsync(
        LinkAccessContext access, CreateLinkGoalConversionRequest request, CancellationToken cancellationToken)
    {
        var lockMaterial = $"{access.EnvironmentId:N}|{request.ExternalConversionId?.Trim()}|{request.IdempotencyKey?.Trim()}|{request.VisitorKey?.Trim()}";
        var lockKey = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(lockMaterial))).ToLowerInvariant();
        return LinkSqlCoordination.ExecuteWithAppLockAsync(db, $"tara-link-conversion:{lockKey}",
            () => RecordConversionCoreAsync(access, request, cancellationToken), cancellationToken);
    }

    private async Task<(LinkGoalConversionDto Conversion, bool Replayed)> RecordConversionCoreAsync(
        LinkAccessContext access, CreateLinkGoalConversionRequest request, CancellationToken cancellationToken)
    {
        await tenants.EnsureEnvironmentAsync(access.EnvironmentId, cancellationToken);
        var errors = new List<string>();
        var goalType = request.GoalType?.Trim() ?? string.Empty;
        if (goalType.Length is 0 or > 64 || goalType.Any(char.IsControl)) errors.Add("GoalType must be 1-64 characters.");
        var visitorKey = request.VisitorKey?.Trim() ?? string.Empty;
        if (visitorKey.Length is 0 or > 128 || visitorKey.Any(char.IsControl)) errors.Add("VisitorKey must be 1-128 characters.");
        if (request.ExternalConversionId is { Length: > 128 } || request.ExternalConversionId?.Any(char.IsControl) == true) errors.Add("ExternalConversionId is invalid.");
        if (request.Value is { Length: > 256 } || request.Value?.Any(char.IsControl) == true) errors.Add("Value is too long or invalid.");
        if (request.IdempotencyKey is { Length: > 128 } || request.IdempotencyKey?.Any(char.IsControl) == true) errors.Add("IdempotencyKey is invalid.");
        var model = (request.AttributionModel ?? "last_click").Trim().ToLowerInvariant();
        if (model is not ("last_click" or "first_click")) errors.Add("AttributionModel must be last_click or first_click.");
        var windowDays = request.AttributionWindowDays ?? configuration.GetValue("Tara:Link:Conversions:AttributionWindowDays", 30);
        if (windowDays is < 1 or > 90) errors.Add("AttributionWindowDays must be between 1 and 90.");
        if (errors.Count > 0) throw new LinkValidationException(errors);

        var now = DateTime.UtcNow;
        var occurred = request.OccurredUtc.HasValue
            ? (request.OccurredUtc.Value.Kind == DateTimeKind.Utc ? request.OccurredUtc.Value : request.OccurredUtc.Value.ToUniversalTime())
            : now;
        if (occurred > now.AddMinutes(5)) throw new LinkValidationException(["OccurredUtc cannot be in the future."]);

        LinkRecord? link = null;
        if (request.LinkId.HasValue)
            link = await tenants.ScopeLinks(db.Links.AsNoTracking(), access)
                .FirstOrDefaultAsync(l => l.Id == request.LinkId.Value && l.DeletedUtc == null, cancellationToken)
                ?? throw new LinkNotFoundException("Link was not found.");
        LinkCampaignRecord? campaign = null;
        if (request.CampaignId.HasValue)
        {
            campaign = await FindAsync(access, request.CampaignId.Value, tracking: false, cancellationToken);
            if (link is not null && link.TenantId != campaign.TenantId)
                throw new LinkValidationException(["Link and campaign belong to different tenants."]);
        }
        if (link is null && campaign is null)
            throw new LinkValidationException(["Either LinkId or CampaignId is required."]);

        var externalId = string.IsNullOrWhiteSpace(request.ExternalConversionId) ? null : request.ExternalConversionId.Trim();
        var idempotencyKey = string.IsNullOrWhiteSpace(request.IdempotencyKey) ? null : request.IdempotencyKey.Trim();
        if (externalId is not null)
        {
            var existing = await db.LinkGoalConversions.AsNoTracking().FirstOrDefaultAsync(c =>
                c.EnvironmentId == access.EnvironmentId && c.ExternalConversionId == externalId, cancellationToken);
            if (existing is not null)
            {
                if (existing.LinkId != link?.Id && existing.CampaignId != campaign?.Id)
                    throw new LinkConflictException("ExternalConversionId was reused for a different link/campaign.", "conversion_idempotency_conflict");
                return (MapConversion(existing), true);
            }
        }
        if (idempotencyKey is not null)
        {
            var existing = await db.LinkGoalConversions.AsNoTracking().FirstOrDefaultAsync(c =>
                c.EnvironmentId == access.EnvironmentId && c.IdempotencyKey == idempotencyKey, cancellationToken);
            if (existing is not null)
                return (MapConversion(existing), true);
        }

        var visitorHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(visitorKey))).ToLowerInvariant();
        var perVisitorLimit = configuration.GetValue("Tara:Link:Conversions:MaxPerVisitorPerHour", 60);
        var hourAgo = now.AddHours(-1);
        var recentVisitorConversions = await db.LinkGoalConversions.AsNoTracking().CountAsync(c =>
            c.EnvironmentId == access.EnvironmentId && c.VisitorKeyHash == visitorHash && c.ReceivedUtc >= hourAgo, cancellationToken);
        if (recentVisitorConversions >= perVisitorLimit)
            throw new LinkQuotaExceededException("conversion_visitor_rate", perVisitorLimit, recentVisitorConversions, rateLimited: true);

        var windowStart = occurred.AddDays(-windowDays);
        var clicksQuery = db.LinkClickEvents.AsNoTracking().Where(e =>
            e.EnvironmentId == access.EnvironmentId && e.OccurredUtc >= windowStart && e.OccurredUtc <= occurred &&
            (e.VisitorKey == visitorKey || e.VisitorKey == visitorHash));
        if (link is not null) clicksQuery = clicksQuery.Where(e => e.LinkId == link.Id);
        if (campaign is not null) clicksQuery = clicksQuery.Where(e => e.LinkId != null &&
            db.Links.Any(l => l.Id == e.LinkId && l.CampaignId == campaign.Id));
        var clicks = model == "first_click"
            ? await clicksQuery.OrderBy(e => e.OccurredUtc).Take(1).ToListAsync(cancellationToken)
            : await clicksQuery.OrderByDescending(e => e.OccurredUtc).Take(1).ToListAsync(cancellationToken);
        var click = clicks.FirstOrDefault();
        if (link is null && click?.LinkId is { } clickLinkId)
            link = await tenants.ScopeLinks(db.Links.AsNoTracking(), access).FirstOrDefaultAsync(l => l.Id == clickLinkId, cancellationToken);
        if (campaign is null && link?.CampaignId is { } linkCampaignId)
            campaign = await db.LinkCampaigns.AsNoTracking().FirstOrDefaultAsync(c => c.Id == linkCampaignId && c.EnvironmentId == access.EnvironmentId, cancellationToken);

        var row = new LinkGoalConversionRecord
        {
            Id = Guid.NewGuid(), EnvironmentId = access.EnvironmentId, TenantId = access.IsTenantScoped ? access.TenantId : campaign?.TenantId ?? link?.TenantId,
            LinkId = link?.Id, CampaignId = campaign?.Id, ExperimentId = click?.ExperimentId, VariantId = click?.VariantId,
            GoalType = goalType, VisitorKeyHash = visitorHash, ExternalConversionId = externalId,
            Value = string.IsNullOrWhiteSpace(request.Value) ? null : request.Value.Trim(), AttributionModel = model,
            IsLate = occurred < now.AddDays(-windowDays), AttributedClickEventId = click?.EventId,
            OccurredUtc = occurred, ReceivedUtc = now, IdempotencyKey = idempotencyKey,
        };
        db.LinkGoalConversions.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        await events.PublishAccessAsync(access, LinkEventCatalog.ConversionRecorded, row.TenantId, row.LinkId,
            new { conversionId = row.Id, campaignId = row.CampaignId, linkId = row.LinkId, goalType = row.GoalType, attributed = click is not null, isLate = row.IsLate }, cancellationToken);
        return (MapConversion(row), false);
    }

    public async Task<IReadOnlyList<LinkGoalConversionDto>> ListConversionsAsync(
        LinkAccessContext access, Guid? linkId, Guid? campaignId, int page, int pageSize, CancellationToken cancellationToken)
    {
        await tenants.EnsureEnvironmentAsync(access.EnvironmentId, cancellationToken);
        var query = db.LinkGoalConversions.AsNoTracking().Where(c => c.EnvironmentId == access.EnvironmentId);
        if (access.IsTenantScoped) query = query.Where(c => c.TenantId == access.TenantId);
        if (linkId.HasValue) query = query.Where(c => c.LinkId == linkId.Value);
        if (campaignId.HasValue) query = query.Where(c => c.CampaignId == campaignId.Value);
        var rows = await query.OrderByDescending(c => c.OccurredUtc)
            .Skip((Math.Max(1, page) - 1) * Math.Clamp(pageSize, 1, 100))
            .Take(Math.Clamp(pageSize, 1, 100)).ToListAsync(cancellationToken);
        return rows.Select(MapConversion).ToList();
    }

    public async Task<LinkCampaignAnalyticsDto> GetAnalyticsAsync(
        LinkAccessContext access, Guid campaignId, DateTime? fromUtc, DateTime? toUtc, CancellationToken cancellationToken)
    {
        var campaign = await FindAsync(access, campaignId, tracking: false, cancellationToken);
        var now = DateTime.UtcNow;
        var to = (toUtc ?? now).ToUniversalTime();
        var from = (fromUtc ?? to.AddDays(-30)).ToUniversalTime();
        if (to <= from) throw new LinkValidationException(["toUtc must be greater than fromUtc."]);
        if (to - from > TimeSpan.FromDays(366)) throw new LinkValidationException(["Analytics range cannot exceed 366 days."]);
        var links = await tenants.ScopeLinks(db.Links.AsNoTracking(), access).Where(l => l.CampaignId == campaignId).ToListAsync(cancellationToken);
        var linkIds = links.Select(l => l.Id).ToList();
        var titleMap = links.ToDictionary(l => l.Id, l => l.Title);
        var events = linkIds.Count == 0 ? new List<LinkClickEventRecord>() :
            await db.LinkClickEvents.AsNoTracking()
                .Where(e => e.EnvironmentId == access.EnvironmentId && e.LinkId != null && linkIds.Contains(e.LinkId.Value) &&
                            e.OccurredUtc >= from && e.OccurredUtc <= to)
                .ToListAsync(cancellationToken);
        var success = events.Where(IsSuccess).ToList();
        var conversions = await db.LinkGoalConversions.AsNoTracking()
            .Where(c => c.EnvironmentId == access.EnvironmentId && c.CampaignId == campaignId && c.OccurredUtc >= from && c.OccurredUtc <= to)
            .ToListAsync(cancellationToken);
        var conversionAvailable = conversions.Count > 0;
        var unique = events.Where(e => !string.IsNullOrEmpty(e.VisitorKey)).Select(e => e.VisitorKey!).Distinct(StringComparer.Ordinal).LongCount();
        List<LinkCampaignBreakdownDto> Breakdown(IEnumerable<LinkClickEventRecord> source, Func<LinkClickEventRecord, string> key) =>
            source.GroupBy(e => string.IsNullOrWhiteSpace(key(e)) ? "Unknown" : key(e))
                .Select(g => new LinkCampaignBreakdownDto(g.Key,
                    g.LongCount(e => IsSuccess(e)),
                    g.Where(e => !string.IsNullOrEmpty(e.VisitorKey)).Select(e => e.VisitorKey!).Distinct(StringComparer.Ordinal).LongCount()))
                .OrderByDescending(x => x.Clicks).ThenBy(x => x.Name, StringComparer.Ordinal).ToList();
        var active = links.Count(l => l.DeletedUtc == null && l.IsEnabled && (l.ValidUntilUtc is null || l.ValidUntilUtc > now));
        var expired = links.Count(l => l.ValidUntilUtc is not null && l.ValidUntilUtc <= now);
        return new LinkCampaignAnalyticsDto(
            campaign.Id, campaign.Name, campaign.Status, from, to,
            events.Count, success.Count, events.Count - success.Count, unique,
            events.LongCount(e => !e.IsBot), events.LongCount(e => e.IsBot),
            links.Count, active, expired,
            conversionAvailable,
            conversionAvailable ? $"Conversions recorded ({conversions.Count} events)" : "Not Available — no valid conversion events recorded",
            conversions.Count,
            conversionAvailable && success.Count > 0 ? Math.Round(conversions.Count * 100.0 / success.Count, 2) : null,
            Breakdown(events, e => e.DeviceType ?? "Unknown"),
            Breakdown(events, e => string.IsNullOrWhiteSpace(e.ReferrerHost) ? "Direct" : e.ReferrerHost!),
            Breakdown(events, e => e.UtmSource ?? "None"),
            Breakdown(events, e => e.UtmMedium ?? "None"),
            Breakdown(events, e => e.UtmCampaign ?? "None"),
            Breakdown(events, e => e.CountryCode ?? "Unknown"),
            Breakdown(events, e => e.LinkId is { } id ? titleMap.GetValueOrDefault(id, id.ToString("N")[..8]) : "Unknown"),
            Breakdown(events, e => e.ExperimentId is { } exp ? $"{exp:N}:{e.VariantId?.ToString("N")[..8] ?? "none"}" : "No experiment"));
    }

    /// <summary>CSV/XLSX report rows for scheduled reports (uses campaign/service-scoped data only).</summary>
    public async Task<(IReadOnlyList<string> Headers, IReadOnlyList<IReadOnlyList<object?>> Rows)> BuildReportRowsAsync(
        Guid environmentId, Guid? tenantId, Guid? campaignId, DateTime fromUtc, DateTime toUtc, CancellationToken cancellationToken)
    {
        var links = await db.Links.AsNoTracking()
            .Where(l => l.EnvironmentId == environmentId && l.DeletedUtc == null &&
                        (!tenantId.HasValue || l.TenantId == tenantId.Value) &&
                        (!campaignId.HasValue || l.CampaignId == campaignId.Value))
            .Select(l => new { l.Id, l.Title, l.Slug, l.CampaignId, l.IsEnabled, l.ValidUntilUtc, l.TotalClicks, l.CreatedUtc })
            .ToListAsync(cancellationToken);
        var ids = links.Select(l => l.Id).ToList();
        var events = ids.Count == 0 ? [] : await db.LinkClickEvents.AsNoTracking()
            .Where(e => e.EnvironmentId == environmentId && e.LinkId != null && ids.Contains(e.LinkId.Value) &&
                        e.OccurredUtc >= fromUtc && e.OccurredUtc <= toUtc)
            .Select(e => new { e.LinkId, e.Outcome, e.IsBot, e.VisitorKey, e.DeviceType, e.CountryCode, e.OccurredUtc })
            .ToListAsync(cancellationToken);
        var conversions = await db.LinkGoalConversions.AsNoTracking()
            .Where(c => c.EnvironmentId == environmentId && c.OccurredUtc >= fromUtc && c.OccurredUtc <= toUtc &&
                        (!tenantId.HasValue || c.TenantId == tenantId.Value) &&
                        (!campaignId.HasValue || c.CampaignId == campaignId.Value))
            .CountAsync(cancellationToken);
        var headers = new List<string> { "LinkTitle", "ShortSlug", "CampaignId", "Clicks", "ValidRedirects", "Bots", "UniqueVisitorsApprox", "ConversionsTotal" };
        var rows = new List<IReadOnlyList<object?>>();
        foreach (var link in links)
        {
            var linkEvents = events.Where(e => e.LinkId == link.Id).ToList();
            var valid = linkEvents.Count(e => IsSuccess(e.Outcome));
            _ = link.TotalClicks;
            var unique = linkEvents.Where(e => !string.IsNullOrEmpty(e.VisitorKey)).Select(e => e.VisitorKey).Distinct().Count();
            rows.Add([link.Title, link.Slug, link.CampaignId?.ToString("D"), linkEvents.Count, valid, linkEvents.Count(e => e.IsBot), unique, conversions]);
        }
        return (headers, rows);
    }

    private static bool IsSuccess(LinkClickEventRecord e) => IsSuccess(e.Outcome);

    private static bool IsSuccess(string? outcome) =>
        string.Equals(outcome, "Redirected", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(outcome, "UsageConsumed", StringComparison.OrdinalIgnoreCase);

    private async Task<LinkCampaignRecord> FindAsync(LinkAccessContext access, Guid id, bool tracking, CancellationToken cancellationToken)
    {
        await tenants.EnsureEnvironmentAsync(access.EnvironmentId, cancellationToken);
        var query = db.LinkCampaigns.Where(c => c.Id == id && c.EnvironmentId == access.EnvironmentId);
        if (access.IsTenantScoped) query = query.Where(c => c.TenantId == access.TenantId);
        if (!tracking) query = query.AsNoTracking();
        return await query.FirstOrDefaultAsync(cancellationToken) ?? throw new LinkNotFoundException("Campaign was not found.");
    }

    private static NormalizedCampaign ValidateRequest(SaveLinkCampaignRequest request)
    {
        var errors = new List<string>();
        var name = request.Name?.Trim() ?? string.Empty;
        if (name.Length is 0 or > 128 || name.Any(char.IsControl)) errors.Add("Campaign name must be between 1 and 128 characters.");
        if (request.Description is { Length: > 1000 }) errors.Add("Description must be at most 1000 characters.");
        if (request.StartUtc.HasValue && request.EndUtc.HasValue && request.EndUtc <= request.StartUtc)
            errors.Add("EndUtc must be greater than StartUtc.");
        var tags = (request.Tags ?? []).Select(t => t?.Trim() ?? string.Empty).Where(t => t.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (tags.Count > 20 || tags.Any(t => t.Length > 64 || t.Any(char.IsControl))) errors.Add("Tags are invalid (max 20, each up to 64 chars).");
        var goals = (request.Goals ?? []).Select(g => g?.Trim() ?? string.Empty).Where(g => g.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (goals.Count > 20 || goals.Any(g => g.Length > 64 || g.Any(char.IsControl))) errors.Add("Goals are invalid (max 20, each up to 64 chars).");
        var utm = request.DefaultUtm ?? new LinkUtmParametersDto();
        foreach (var (label, value) in new (string, string?)[] { ("utm_source", utm.Source), ("utm_medium", utm.Medium), ("utm_campaign", utm.Campaign), ("utm_term", utm.Term), ("utm_content", utm.Content) })
        {
            if (value is { Length: > 256 } || value?.Any(char.IsControl) == true) errors.Add($"{label} is invalid.");
        }
        if (errors.Count > 0) throw new LinkValidationException(errors);
        return new NormalizedCampaign(name, request.Description?.Trim() is { Length: > 0 } d ? d : null,
            request.Owner?.Trim() is { Length: > 0 } o ? o : null, request.ApplicationId, request.StartUtc, request.EndUtc, tags, goals, utm);
    }

    private static IEnumerable<KeyValuePair<string, string>> ParseQuery(string query)
    {
        if (string.IsNullOrEmpty(query)) yield break;
        foreach (var part in query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var idx = part.IndexOf('=');
            var key = Uri.UnescapeDataString(idx < 0 ? part : part[..idx]);
            var value = idx < 0 ? string.Empty : Uri.UnescapeDataString(part[(idx + 1)..]);
            if (key.Length > 0) yield return new(key, value);
        }
    }

    private static string LinkStatus(LinkRecord link)
    {
        var now = DateTime.UtcNow;
        if (link.DeletedUtc is not null) return "Deleted";
        if (!link.IsEnabled) return "Disabled";
        if (link.ValidUntilUtc is not null && link.ValidUntilUtc <= now) return "Expired";
        return "Active";
    }

    public static LinkCampaignDto Map(LinkCampaignRecord row) =>
        new(row.Id, row.EnvironmentId, row.TenantId, row.ApplicationId, row.Name, row.Description, row.Owner, row.Status,
            row.StartUtc, row.EndUtc, LinkEnterpriseJson.ReadStringList(row.TagsJson), LinkEnterpriseJson.ReadStringList(row.GoalsJson),
            LinkEnterpriseJson.Deserialize(row.DefaultUtmJson, new LinkUtmParametersDto()),
            row.CreatedUtc, row.UpdatedUtc, row.CreatedBy, row.UpdatedBy, CurrentEtag(row));

    public static LinkGoalConversionDto MapConversion(LinkGoalConversionRecord row) =>
        new(row.Id, row.EnvironmentId, row.TenantId, row.LinkId, row.CampaignId, row.ExperimentId, row.VariantId,
            row.GoalType, row.ExternalConversionId, row.Value, row.AttributionModel, row.IsLate, row.AttributedClickEventId,
            row.OccurredUtc, row.ReceivedUtc);

    private sealed record NormalizedCampaign(
        string Name, string? Description, string? Owner, Guid? ApplicationId, DateTime? StartUtc, DateTime? EndUtc,
        IReadOnlyList<string> Tags, IReadOnlyList<string> Goals, LinkUtmParametersDto DefaultUtm);
}
