using Microsoft.EntityFrameworkCore;
using TARA.Common.Links;
using TARA.Contracts.Links;
using TARA.Persistence.Entities;

namespace TARA.Persistence.Links;

public sealed class LinkAnalyticsService(
    TaraDbContext db,
    LinkTenantStore tenants,
    LinkSettingsService settings)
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
                OccurredUtc = ev.OccurredUtc.Kind == DateTimeKind.Utc ? ev.OccurredUtc : ev.OccurredUtc.ToUniversalTime(),
                ReceivedUtc = now,
                Outcome = outcome,
                RedirectStatus = ev.RedirectStatus,
                ResolutionMs = Math.Max(0, ev.ResolutionMs),
                VisitorKey = string.IsNullOrWhiteSpace(ev.VisitorKey) ? null : ev.VisitorKey[..Math.Min(64, ev.VisitorKey.Length)],
                ReferrerHost = string.IsNullOrWhiteSpace(ev.ReferrerHost) ? null : ev.ReferrerHost[..Math.Min(256, ev.ReferrerHost.Length)],
                IsBot = ev.IsBot,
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

    private static bool IsSuccess(string outcome) =>
        string.Equals(outcome, "Redirected", StringComparison.OrdinalIgnoreCase);

    private static bool IsWithinValidity(LinkRecord link, DateTime now) =>
        (link.ValidFromUtc == null || link.ValidFromUtc <= now) &&
        (link.ValidUntilUtc == null || link.ValidUntilUtc > now);

    private static double Percentile(double[] sorted, double p)
    {
        if (sorted.Length == 0) return 0;
        var index = (int)Math.Ceiling(sorted.Length * p) - 1;
        return Math.Round(sorted[Math.Clamp(index, 0, sorted.Length - 1)], 2);
    }
}
