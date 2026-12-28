using Microsoft.EntityFrameworkCore;
using TARA.Common.Links;
using TARA.Contracts.Links;
using TARA.Persistence.Entities;

namespace TARA.Persistence.Links;

public sealed class LinkAnalyticsService(
    TaraDbContext db,
    LinkTenantStore tenants,
    LinkSettingsService settings,
    LinkCacheService? cache = null)
{
    public async Task<int> IngestAsync(LinkAnalyticsIngestRequest request, CancellationToken cancellationToken)
    {
        if (request.Events is null || request.Events.Count == 0)
            return 0;
        if (request.Events.Count > 1000)
            throw new LinkValidationException(["At most 1000 events can be ingested per request."]);

        var now = DateTime.UtcNow;
        var ids = request.Events.Select(e => e.EventId).Where(id => id != Guid.Empty).Distinct().ToList();
        var existingIds = await db.LinkClickEvents.AsNoTracking()
            .Where(e => ids.Contains(e.EventId))
            .Select(e => e.EventId)
            .ToListAsync(cancellationToken);
        var seen = new HashSet<Guid>(existingIds);
        var accepted = 0;
        var linkCounters = new Dictionary<Guid, int>();

        foreach (var ev in request.Events)
        {
            if (ev.EventId == Guid.Empty || !seen.Add(ev.EventId))
                continue;

            var outcome = string.IsNullOrWhiteSpace(ev.Outcome) ? "Error" : ev.Outcome.Trim();
            if (outcome.Length > 32) outcome = outcome[..32];
            db.LinkClickEvents.Add(new LinkClickEventRecord
            {
                EventId = ev.EventId,
                EnvironmentId = ev.EnvironmentId,
                TenantId = ev.TenantId,
                LinkId = ev.LinkId,
                DomainId = ev.DomainId,
                DestinationId = ev.DestinationId,
                RuleId = ev.RuleId,
                ExperimentId = ev.ExperimentId,
                VariantId = ev.VariantId,
                DecisionReason = Clip(ev.DecisionReason, 64),
                PolicyVersion = ev.PolicyVersion,
                CorrelationId = Clip(ev.CorrelationId, 128),
                OccurredUtc = ev.OccurredUtc.Kind == DateTimeKind.Utc ? ev.OccurredUtc : ev.OccurredUtc.ToUniversalTime(),
                ReceivedUtc = now,
                Outcome = outcome,
                RedirectStatus = ev.RedirectStatus,
                ResolutionMs = Math.Max(0, ev.ResolutionMs),
                VisitorKey = Clip(ev.VisitorKey, 64),
                ReferrerHost = Clip(ev.ReferrerHost, 256),
                IsBot = ev.IsBot,
                DeviceType = Clip(ev.DeviceType, 32),
                Browser = Clip(ev.Browser, 64),
                OperatingSystem = Clip(ev.OperatingSystem, 64),
                CountryCode = Clip(ev.CountryCode, 8),
                UtmSource = Clip(ev.UtmSource, 128),
                UtmMedium = Clip(ev.UtmMedium, 128),
                UtmCampaign = Clip(ev.UtmCampaign, 128),
                UtmTerm = Clip(ev.UtmTerm, 128),
                UtmContent = Clip(ev.UtmContent, 128),
            });
            accepted++;
            if (string.Equals(outcome, "Redirected", StringComparison.OrdinalIgnoreCase) && ev.LinkId.HasValue)
            {
                linkCounters.TryGetValue(ev.LinkId.Value, out var count);
                linkCounters[ev.LinkId.Value] = count + 1;
            }
        }

        if (accepted > 0)
        {
            var linkIds = linkCounters.Keys.ToList();
            var links = await db.Links.Where(l => linkIds.Contains(l.Id)).ToListAsync(cancellationToken);
            foreach (var link in links)
            {
                var increment = linkCounters[link.Id];
                link.TotalClicks += increment;
                link.LastAccessedUtc = now;
            }

            await db.SaveChangesAsync(cancellationToken);
            if (cache is { Enabled: true })
            {
                foreach (var envId in request.Events.Select(e => e.EnvironmentId).Where(id => id != Guid.Empty).Distinct())
                    await cache.InvalidateEnvironmentAsync(envId, cancellationToken);
            }
        }

        return accepted;
    }

    public async Task<LinkAnalyticsSummaryDto> GetSummaryAsync(
        LinkAccessContext access,
        DateTime? fromUtc,
        DateTime? toUtc,
        Guid? domainId,
        Guid? categoryId,
        Guid? tagId,
        Guid? tenantId,
        CancellationToken cancellationToken)
    {
        await tenants.EnsureEnvironmentAsync(access.EnvironmentId, cancellationToken);
        var now = DateTime.UtcNow;
        var from = (fromUtc ?? now.AddDays(-7)).ToUniversalTime();
        var to = (toUtc ?? now).ToUniversalTime();
        if (to <= from) throw new LinkValidationException(["toUtc must be greater than fromUtc."]);

        var linksQuery = tenants.ScopeLinks(db.Links.AsNoTracking(), access);
        if (tenantId.HasValue && !access.IsTenantScoped)
            linksQuery = linksQuery.Where(l => l.TenantId == tenantId.Value);
        if (domainId.HasValue)
            linksQuery = linksQuery.Where(l => l.DomainId == domainId.Value);
        if (categoryId.HasValue)
            linksQuery = linksQuery.Where(l => l.CategoryId == categoryId.Value);
        if (tagId.HasValue)
            linksQuery = linksQuery.Where(l => l.TagMappings.Any(m => m.TagId == tagId.Value));

        var links = await linksQuery
            .Include(l => l.Domain)
            .ToListAsync(cancellationToken);
        var activeLinks = links.Where(l => l.DeletedUtc == null).ToList();
        var activeCount = activeLinks.Count(l => l.IsEnabled && IsWithinValidity(l, now));
        var disabledCount = activeLinks.Count(l => !l.IsEnabled);
        var expiredCount = activeLinks.Count(l => l.IsEnabled && !IsWithinValidity(l, now));
        var createdToday = activeLinks.Count(l => l.CreatedUtc.Date == now.Date);

        var linkIds = activeLinks.Select(l => l.Id).ToList();
        var eventsQuery = db.LinkClickEvents.AsNoTracking()
            .Where(e => e.EnvironmentId == access.EnvironmentId && e.OccurredUtc >= from && e.OccurredUtc <= to);
        if (access.IsTenantScoped)
        {
            var scopedTenant = access.TenantId ?? Guid.Empty;
            eventsQuery = eventsQuery.Where(e => e.TenantId == scopedTenant);
        }
        else if (tenantId.HasValue)
        {
            eventsQuery = eventsQuery.Where(e => e.TenantId == tenantId.Value);
        }

        if (domainId.HasValue || categoryId.HasValue || tagId.HasValue)
            eventsQuery = eventsQuery.Where(e => e.LinkId != null && linkIds.Contains(e.LinkId.Value));

        var events = await eventsQuery.ToListAsync(cancellationToken);
        var clicks = events.Where(e => IsSuccess(e.Outcome)).ToList();
        var errors = events.Count - clicks.Count;
        var clicksToday = clicks.Count(e => e.OccurredUtc.Date == now.Date);

        var linkLookup = activeLinks.ToDictionary(l => l.Id);
        var topLinks = clicks
            .Where(e => e.LinkId.HasValue && linkLookup.ContainsKey(e.LinkId.Value))
            .GroupBy(e => e.LinkId!.Value)
            .Select(g =>
            {
                var link = linkLookup[g.Key];
                return new TopLinkDto(link.Id, link.Title, $"https://{link.Domain.Host}/{link.Slug}", g.LongCount());
            })
            .OrderByDescending(x => x.Clicks)
            .Take(10)
            .ToList();

        var timeline = clicks
            .GroupBy(e => e.OccurredUtc.Date)
            .OrderBy(g => g.Key)
            .Select(g => new LinkAnalyticsPointDto(
                DateTime.SpecifyKind(g.Key, DateTimeKind.Utc),
                g.LongCount(),
                events.Count(e => e.OccurredUtc.Date == g.Key && !IsSuccess(e.Outcome))))
            .ToList();

        var topDomains = activeLinks
            .GroupBy(l => l.Domain.Host)
            .Select(g => new LinkAnalyticsBreakdownDto(
                g.Key,
                clicks.LongCount(e => e.LinkId.HasValue && g.Any(l => l.Id == e.LinkId.Value))))
            .OrderByDescending(x => x.Clicks)
            .Take(10)
            .ToList();

        var totalClicks = activeLinks.Sum(l => l.TotalClicks);
        var errorRate = events.Count == 0 ? 0 : Math.Round(errors * 100.0 / events.Count, 2);
        return new LinkAnalyticsSummaryDto(
            activeLinks.Count,
            activeCount,
            disabledCount,
            expiredCount,
            createdToday,
            clicksToday,
            totalClicks,
            errorRate,
            topLinks,
            timeline,
            topDomains);
    }

    public async Task<LinkAnalyticsDto> GetLinkAnalyticsAsync(
        LinkAccessContext access,
        Guid linkId,
        DateTime? fromUtc,
        DateTime? toUtc,
        CancellationToken cancellationToken)
    {
        await tenants.EnsureEnvironmentAsync(access.EnvironmentId, cancellationToken);
        var linkExists = await tenants.ScopeLinks(db.Links.AsNoTracking(), access)
            .AnyAsync(l => l.Id == linkId, cancellationToken);
        if (!linkExists)
            throw new LinkNotFoundException("Link was not found.");

        var now = DateTime.UtcNow;
        var from = (fromUtc ?? now.AddDays(-30)).ToUniversalTime();
        var to = (toUtc ?? now).ToUniversalTime();
        if (to <= from) throw new LinkValidationException(["toUtc must be greater than fromUtc."]);

        var events = await db.LinkClickEvents.AsNoTracking()
            .Where(e => e.EnvironmentId == access.EnvironmentId && e.LinkId == linkId &&
                        e.OccurredUtc >= from && e.OccurredUtc <= to)
            .ToListAsync(cancellationToken);
        var successes = events.Where(e => IsSuccess(e.Outcome)).ToList();
        var resolution = events.Select(e => (double)e.ResolutionMs).OrderBy(x => x).ToArray();

        return new LinkAnalyticsDto(
            linkId,
            events.LongCount(),
            events.Where(e => e.VisitorKey != null).Select(e => e.VisitorKey!).Distinct().LongCount(),
            successes.LongCount(),
            events.LongCount(e => !IsSuccess(e.Outcome)),
            events.LongCount(e => string.Equals(e.Outcome, "Expired", StringComparison.OrdinalIgnoreCase)),
            events.LongCount(e => string.Equals(e.Outcome, "Disabled", StringComparison.OrdinalIgnoreCase)),
            events.LongCount(e => string.Equals(e.Outcome, "NotFound", StringComparison.OrdinalIgnoreCase)),
            events.GroupBy(e => e.OccurredUtc.Date).OrderBy(g => g.Key)
                .Select(g => new LinkAnalyticsPointDto(
                    DateTime.SpecifyKind(g.Key, DateTimeKind.Utc),
                    g.LongCount(e => IsSuccess(e.Outcome)),
                    g.LongCount(e => !IsSuccess(e.Outcome))))
                .ToList(),
            events.GroupBy(e => new DateTime(e.OccurredUtc.Year, e.OccurredUtc.Month, e.OccurredUtc.Day, e.OccurredUtc.Hour, 0, 0, DateTimeKind.Utc))
                .OrderBy(g => g.Key)
                .Select(g => new LinkAnalyticsPointDto(
                    g.Key,
                    g.LongCount(e => IsSuccess(e.Outcome)),
                    g.LongCount(e => !IsSuccess(e.Outcome))))
                .ToList(),
            resolution.Length == 0 ? 0 : Math.Round(resolution.Average(), 2),
            Percentile(resolution, 0.95),
            Percentile(resolution, 0.99));
    }

    /// <summary>
    /// Advanced reporting. Closed hourly buckets are served from rollups (allowing raw event retention purge),
    /// while hours without a rollup (recent/in-flight) are computed from raw events. Unique visitors are approximate.
    /// </summary>
    public async Task<LinkAdvancedAnalyticsDto> GetAdvancedAsync(
        LinkAccessContext access,
        DateTime? fromUtc,
        DateTime? toUtc,
        Guid? domainId,
        Guid? categoryId,
        Guid? tagId,
        Guid? tenantId,
        Guid? linkId,
        CancellationToken cancellationToken)
    {
        await tenants.EnsureEnvironmentAsync(access.EnvironmentId, cancellationToken);
        var now = DateTime.UtcNow;
        var from = (fromUtc ?? now.AddDays(-7)).ToUniversalTime();
        var to = (toUtc ?? now).ToUniversalTime();
        if (to <= from) throw new LinkValidationException(["toUtc must be greater than fromUtc."]);
        if ((to - from).TotalDays > 800)
            throw new LinkValidationException(["The analytics date range cannot exceed 800 days."]);

        var scopedLinks = await tenants.ScopeLinks(db.Links.AsNoTracking(), access)
            .Select(l => new LinkMeta(
                l.Id,
                l.TenantId,
                l.DomainId,
                l.CategoryId,
                l.Category != null ? l.Category.Name : null,
                l.Domain.Host))
            .ToListAsync(cancellationToken);
        var linkMeta = scopedLinks.ToDictionary(l => l.Id);

        if (linkId.HasValue && !linkMeta.ContainsKey(linkId.Value))
            throw new LinkNotFoundException("Link was not found.");

        IEnumerable<LinkMeta> filteredMeta = scopedLinks;
        if (tenantId.HasValue && !access.IsTenantScoped)
            filteredMeta = filteredMeta.Where(l => l.TenantId == tenantId.Value);
        if (domainId.HasValue)
            filteredMeta = filteredMeta.Where(l => l.DomainId == domainId.Value);
        if (categoryId.HasValue)
            filteredMeta = filteredMeta.Where(l => l.CategoryId == categoryId.Value);
        if (linkId.HasValue)
            filteredMeta = filteredMeta.Where(l => l.Id == linkId.Value);
        if (tagId.HasValue)
        {
            var taggedIds = await db.LinkTagMappings.AsNoTracking()
                .Where(m => m.TagId == tagId.Value)
                .Select(m => m.LinkId)
                .ToListAsync(cancellationToken);
            filteredMeta = filteredMeta.Where(l => taggedIds.Contains(l.Id));
        }

        var allowedLinks = filteredMeta.ToList();
        var allowedIds = allowedLinks.Select(l => l.Id).ToHashSet();
        var linkFilterActive = domainId.HasValue || categoryId.HasValue || tagId.HasValue || linkId.HasValue;

        var environmentName = await db.Environments.AsNoTracking()
            .Where(e => e.Id == access.EnvironmentId)
            .Select(e => e.Name)
            .FirstOrDefaultAsync(cancellationToken) ?? access.EnvironmentId.ToString("D");
        var tenantNames = await db.Tenants.AsNoTracking()
            .Where(t => t.EnvironmentId == access.EnvironmentId)
            .Select(t => new { t.Id, t.ExternalKey })
            .ToListAsync(cancellationToken);
        var tenantLookup = tenantNames.ToDictionary(t => t.Id, t => t.ExternalKey);
        var domainNames = await db.LinkDomains.AsNoTracking()
            .Where(d => d.EnvironmentId == access.EnvironmentId)
            .Select(d => new { d.Id, d.Host })
            .ToListAsync(cancellationToken);
        var domainLookup = domainNames.ToDictionary(d => d.Id, d => d.Host);

        var rawEvents = await db.LinkClickEvents.AsNoTracking()
            .Where(e => e.EnvironmentId == access.EnvironmentId && e.OccurredUtc >= from && e.OccurredUtc <= to)
            .ToListAsync(cancellationToken);
        if (access.IsTenantScoped)
        {
            var tenant = access.TenantId ?? Guid.Empty;
            rawEvents = rawEvents.Where(e => e.TenantId == tenant).ToList();
        }
        else if (tenantId.HasValue)
        {
            rawEvents = rawEvents.Where(e => e.TenantId == tenantId.Value).ToList();
        }
        rawEvents = rawEvents.Where(e => MatchesLinkFilter(e.LinkId, e.DomainId, allowedIds, domainId, linkFilterActive)).ToList();

        var hourFrom = new DateTime(from.Year, from.Month, from.Day, from.Hour, 0, 0, DateTimeKind.Utc);
        var hourTo = new DateTime(to.Year, to.Month, to.Day, to.Hour, 0, 0, DateTimeKind.Utc);
        var hourlyStats = await db.LinkHourlyStatistics.AsNoTracking()
            .Where(s => s.EnvironmentId == access.EnvironmentId && s.HourUtc >= hourFrom && s.HourUtc <= hourTo)
            .ToListAsync(cancellationToken);
        hourlyStats = hourlyStats
            .Where(s => MatchesLinkFilter(s.LinkId == Guid.Empty ? null : s.LinkId, s.DomainId, allowedIds, domainId, linkFilterActive))
            .Where(s => !access.IsTenantScoped || s.TenantId == (access.TenantId ?? Guid.Empty))
            .Where(s => !tenantId.HasValue || access.IsTenantScoped || s.TenantId == tenantId.Value)
            .Where(s => !linkId.HasValue || s.LinkId == linkId.Value)
            .ToList();
        if (categoryId.HasValue || tagId.HasValue)
        {
            hourlyStats = hourlyStats.Where(s => allowedIds.Contains(s.LinkId)).ToList();
        }

        var rolledHours = hourlyStats.Select(s => s.HourUtc).Distinct().ToHashSet();
        var rawByHour = rawEvents
            .GroupBy(e => new DateTime(e.OccurredUtc.Year, e.OccurredUtc.Month, e.OccurredUtc.Day, e.OccurredUtc.Hour, 0, 0, DateTimeKind.Utc))
            .ToDictionary(g => g.Key, g => g.ToList());
        var allHours = rolledHours.Concat(rawByHour.Keys).Distinct().OrderBy(h => h).ToList();

        List<LinkDimensionStatisticRecord> hourlyDimensions = [];
        if (rolledHours.Count > 0)
        {
            hourlyDimensions = await db.LinkDimensionStatistics.AsNoTracking()
                .Where(s => s.EnvironmentId == access.EnvironmentId &&
                            s.Granularity == "hourly" &&
                            rolledHours.Contains(s.BucketStartUtc))
                .ToListAsync(cancellationToken);
        }
        hourlyDimensions = hourlyDimensions
            .Where(s => MatchesLinkFilter(s.LinkId == Guid.Empty ? null : s.LinkId, s.DomainId, allowedIds, domainId, linkFilterActive))
            .Where(s => !access.IsTenantScoped || s.TenantId == (access.TenantId ?? Guid.Empty))
            .Where(s => !tenantId.HasValue || access.IsTenantScoped || s.TenantId == tenantId.Value)
            .Where(s => !linkId.HasValue || s.LinkId == linkId.Value)
            .Where(s => !categoryId.HasValue && !tagId.HasValue || allowedIds.Contains(s.LinkId))
            .ToList();

        long totalClicks = 0, totalErrors = 0, totalUnique = 0;
        long resolutionCount = 0;
        double weightedP95 = 0, weightedP99 = 0;
        var byDay = new Dictionary<DateTime, (long Clicks, long Errors)>();
        var byHour = new Dictionary<DateTime, (long Clicks, long Errors)>();
        var clicksByLink = new Dictionary<Guid, long>();
        var dimClicks = new Dictionary<string, Dictionary<string, long>>();
        var dimUnique = new Dictionary<string, Dictionary<string, long>>();

        void AddDimension(string type, string value, long clicks, long unique)
        {
            var c = dimClicks.TryGetValue(type, out var map) ? map : dimClicks[type] = new Dictionary<string, long>(StringComparer.Ordinal);
            c[value] = c.GetValueOrDefault(value) + clicks;
            var u = dimUnique.TryGetValue(type, out var umap) ? umap : dimUnique[type] = new Dictionary<string, long>(StringComparer.Ordinal);
            u[value] = u.GetValueOrDefault(value) + unique;
        }

        foreach (var hour in allHours)
        {
            long hourClicks = 0, hourErrors = 0, hourUnique = 0, hourResCount = 0;
            var hourP95 = 0.0;
            var hourP99 = 0.0;
            if (rolledHours.Contains(hour))
            {
                var rows = hourlyStats.Where(s => s.HourUtc == hour).ToList();
                foreach (var row in rows)
                {
                    hourClicks += row.Clicks;
                    hourErrors += row.Errors;
                    hourUnique += row.UniqueVisitorsApprox;
                    hourResCount += row.ResolutionCount;
                    hourP95 += row.P95ResolutionMs * row.ResolutionCount;
                    hourP99 += row.P99ResolutionMs * row.ResolutionCount;
                    if (row.LinkId != Guid.Empty)
                        clicksByLink[row.LinkId] = clicksByLink.GetValueOrDefault(row.LinkId) + row.Clicks;
                }

                foreach (var dim in hourlyDimensions.Where(d => d.BucketStartUtc == hour))
                    AddDimension(dim.DimensionType, dim.DimensionValue, dim.Clicks, dim.UniqueVisitorsApprox);
            }
            else if (rawByHour.TryGetValue(hour, out var events))
            {
                var resolution = events.Select(e => (double)Math.Max(0, e.ResolutionMs)).OrderBy(x => x).ToArray();
                hourClicks = events.Count(e => IsSuccess(e.Outcome));
                hourErrors = events.Count - hourClicks;
                hourUnique = events.Where(e => !string.IsNullOrEmpty(e.VisitorKey)).Select(e => e.VisitorKey!).Distinct(StringComparer.Ordinal).LongCount();
                hourResCount = resolution.Length;
                hourP95 = Percentile(resolution, 0.95) * resolution.Length;
                hourP99 = Percentile(resolution, 0.99) * resolution.Length;
                foreach (var g in events.Where(e => e.LinkId.HasValue).GroupBy(e => e.LinkId!.Value))
                    clicksByLink[g.Key] = clicksByLink.GetValueOrDefault(g.Key) + g.LongCount(e => IsSuccess(e.Outcome));
                foreach (var type in new[]
                         {
                             "browser", "os", "device", "bot", "referrer", "utm_source", "utm_medium",
                             "utm_campaign", "country", "outcome",
                         })
                {
                    foreach (var g in events.GroupBy(e => DimensionValue(type, e)))
                    {
                        AddDimension(
                            type,
                            g.Key,
                            g.LongCount(e => IsSuccess(e.Outcome)),
                            g.Where(e => !string.IsNullOrEmpty(e.VisitorKey)).Select(e => e.VisitorKey!).Distinct(StringComparer.Ordinal).LongCount());
                    }
                }
            }

            totalClicks += hourClicks;
            totalErrors += hourErrors;
            totalUnique += hourUnique;
            resolutionCount += hourResCount;
            weightedP95 += hourP95;
            weightedP99 += hourP99;
            byHour[hour] = (hourClicks, hourErrors);
            var day = hour.Date;
            byDay[day] = (byDay.GetValueOrDefault(day).Clicks + hourClicks, byDay.GetValueOrDefault(day).Errors + hourErrors);
        }

        var totalEvents = totalClicks + totalErrors;
        var errorRate = totalEvents == 0 ? 0 : Math.Round(totalErrors * 100.0 / totalEvents, 2);

        var tagNames = new Dictionary<Guid, string>();
        var clicksByTag = new Dictionary<string, long>(StringComparer.Ordinal);
        if (clicksByLink.Count > 0)
        {
            var ids = clicksByLink.Keys.ToList();
            var tagRows = await db.LinkTagMappings.AsNoTracking()
                .Where(m => ids.Contains(m.LinkId))
                .Select(m => new { m.LinkId, m.Tag.Id, m.Tag.Name })
                .ToListAsync(cancellationToken);
            foreach (var row in tagRows)
            {
                tagNames[row.Id] = row.Name;
                clicksByTag[row.Name] = clicksByTag.GetValueOrDefault(row.Name) + clicksByLink.GetValueOrDefault(row.LinkId);
            }
        }

        var linksById = linkMeta;
        var byDomain = new Dictionary<string, long>(StringComparer.Ordinal);
        var byTenant = new Dictionary<string, long>(StringComparer.Ordinal);
        var byCategory = new Dictionary<string, long>(StringComparer.Ordinal);
        foreach (var (id, clicks) in clicksByLink)
        {
            if (!linksById.TryGetValue(id, out var meta))
                continue;
            var domainName = domainLookup.GetValueOrDefault(meta.DomainId, meta.DomainHost);
            byDomain[domainName] = byDomain.GetValueOrDefault(domainName) + clicks;
            var tenantName = tenantLookup.GetValueOrDefault(meta.TenantId, meta.TenantId.ToString("D"));
            byTenant[tenantName] = byTenant.GetValueOrDefault(tenantName) + clicks;
            var categoryName = meta.CategoryName ?? "Uncategorized";
            byCategory[categoryName] = byCategory.GetValueOrDefault(categoryName) + clicks;
        }

        return new LinkAdvancedAnalyticsDto(
            access.EnvironmentId,
            from,
            to,
            totalClicks,
            totalUnique,
            totalErrors,
            errorRate,
            resolutionCount == 0 ? 0 : Math.Round(weightedP95 / resolutionCount, 2),
            resolutionCount == 0 ? 0 : Math.Round(weightedP99 / resolutionCount, 2),
            IncludesRawEvents: allHours.Any(h => !rolledHours.Contains(h)),
            byDay.OrderBy(p => p.Key).Select(p => new LinkAnalyticsPointDto(DateTime.SpecifyKind(p.Key, DateTimeKind.Utc), p.Value.Clicks, p.Value.Errors)).ToList(),
            byHour.OrderBy(p => p.Key).Select(p => new LinkAnalyticsPointDto(p.Key, p.Value.Clicks, p.Value.Errors)).ToList(),
            ToBreakdown(byDomain),
            ToBreakdown(byTenant),
            ToBreakdown(byCategory),
            ToBreakdown(clicksByTag),
            ToBreakdown(dimClicks.GetValueOrDefault("browser")),
            ToBreakdown(dimClicks.GetValueOrDefault("os")),
            ToBreakdown(dimClicks.GetValueOrDefault("device")),
            ToBreakdown(dimClicks.GetValueOrDefault("bot")),
            ToBreakdown(dimClicks.GetValueOrDefault("referrer")),
            ToBreakdown(dimClicks.GetValueOrDefault("utm_source")),
            ToBreakdown(dimClicks.GetValueOrDefault("utm_medium")),
            ToBreakdown(dimClicks.GetValueOrDefault("utm_campaign")),
            ToBreakdown(dimClicks.GetValueOrDefault("country")),
            ToBreakdown(dimClicks.GetValueOrDefault("outcome")?.Where(p => !string.Equals(p.Key, "Redirected", StringComparison.OrdinalIgnoreCase)).ToDictionary(p => p.Key, p => p.Value)),
            [new LinkAnalyticsBreakdownDto(environmentName, totalClicks)]);
    }

    public async Task<int> DeleteExpiredEventsAsync(CancellationToken cancellationToken)
    {
        var envIds = await db.Environments.AsNoTracking().Select(e => e.Id).ToListAsync(cancellationToken);
        var total = 0;
        foreach (var envId in envIds)
        {
            var effective = await settings.GetEffectiveAsync(envId, cancellationToken);
            var cutoff = DateTime.UtcNow.AddDays(-Math.Max(1, effective.AnalyticsRawRetentionDays));
            var old = await db.LinkClickEvents
                .Where(e => e.EnvironmentId == envId && e.OccurredUtc < cutoff)
                .ToListAsync(cancellationToken);
            if (old.Count == 0) continue;
            db.LinkClickEvents.RemoveRange(old);
            total += old.Count;
        }

        if (total > 0) await db.SaveChangesAsync(cancellationToken);
        return total;
    }

    private static bool MatchesLinkFilter(Guid? linkId, Guid? domainId, HashSet<Guid> allowedIds, Guid? requestedDomainId, bool linkFilterActive)
    {
        if (!linkFilterActive)
            return true;
        if (linkId.HasValue && allowedIds.Contains(linkId.Value))
            return true;
        if (!linkId.HasValue && requestedDomainId.HasValue && domainId == requestedDomainId)
            return true;
        return false;
    }

    private static string DimensionValue(string type, LinkClickEventRecord ev) => type switch
    {
        "browser" => Clip(ev.Browser, 64) ?? "Unknown",
        "os" => Clip(ev.OperatingSystem, 64) ?? "Unknown",
        "device" => Clip(ev.DeviceType, 32) ?? "Unknown",
        "bot" => ev.IsBot ? "true" : "false",
        "referrer" => Clip(ev.ReferrerHost, 256) ?? "direct",
        "utm_source" => Clip(ev.UtmSource, 128) ?? "none",
        "utm_medium" => Clip(ev.UtmMedium, 128) ?? "none",
        "utm_campaign" => Clip(ev.UtmCampaign, 128) ?? "none",
        "country" => Clip(ev.CountryCode, 8) ?? "unknown",
        "outcome" => Clip(ev.Outcome, 32) ?? "Error",
        _ => "unknown",
    };

    private static IReadOnlyList<LinkAnalyticsBreakdownDto> ToBreakdown(Dictionary<string, long>? map) =>
        map is null
            ? []
            : map.OrderByDescending(p => p.Value).ThenBy(p => p.Key, StringComparer.Ordinal)
                .Select(p => new LinkAnalyticsBreakdownDto(p.Key, p.Value)).ToList();

    private static string? Clip(string? value, int max)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var trimmed = value.Trim();
        return trimmed.Length > max ? trimmed[..max] : trimmed;
    }

    private static bool IsSuccess(string outcome) =>
        string.Equals(outcome, "Redirected", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(outcome, "UsageConsumed", StringComparison.OrdinalIgnoreCase);

    private static bool IsWithinValidity(LinkRecord link, DateTime now) =>
        (link.ValidFromUtc == null || link.ValidFromUtc <= now) &&
        (link.ValidUntilUtc == null || link.ValidUntilUtc > now);

    private static double Percentile(double[] sorted, double p)
    {
        if (sorted.Length == 0) return 0;
        var index = (int)Math.Ceiling(sorted.Length * p) - 1;
        return Math.Round(sorted[Math.Clamp(index, 0, sorted.Length - 1)], 2);
    }

    private sealed record LinkMeta(
        Guid Id,
        Guid TenantId,
        Guid DomainId,
        Guid? CategoryId,
        string? CategoryName,
        string DomainHost);
}
