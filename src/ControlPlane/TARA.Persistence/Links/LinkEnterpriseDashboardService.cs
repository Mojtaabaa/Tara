using Microsoft.Extensions.Configuration;
using Microsoft.EntityFrameworkCore;
using TARA.Contracts.Links;
using TARA.Contracts.Security;
using TARA.Persistence.Entities;

namespace TARA.Persistence.Links;

public sealed class LinkEnterpriseDashboardService(
    TaraDbContext db,
    LinkTenantStore tenants,
    LinkEnterprisePolicyService policies)
{
    public async Task<LinkEnterpriseDashboardDto> GetDashboardAsync(LinkAccessContext access, CancellationToken cancellationToken)
    {
        await tenants.EnsureEnvironmentAsync(access.EnvironmentId, cancellationToken);
        var env = access.EnvironmentId;
        var now = DateTime.UtcNow;
        Guid? tenantFilter = access.IsTenantScoped ? access.TenantId : null;
        var linksQuery = db.Links.AsNoTracking().Where(l => l.EnvironmentId == env);
        if (tenantFilter.HasValue) linksQuery = linksQuery.Where(l => l.TenantId == tenantFilter.Value);
        var links = await linksQuery.Select(l => new
        {
            l.Id, l.TenantId, l.IsEnabled, l.ValidUntilUtc, l.DeletedUtc, l.PasswordHash, l.UsageLimit, l.ArchivedUtc,
        }).ToListAsync(cancellationToken);
        var activeLinks = links.Where(l => l.DeletedUtc == null && l.IsEnabled && (l.ValidUntilUtc == null || l.ValidUntilUtc > now) && l.ArchivedUtc == null).ToList();
        var expiredLinks = links.Count(l => l.DeletedUtc == null && l.ValidUntilUtc != null && l.ValidUntilUtc <= now && l.ArchivedUtc == null);
        var archived = links.Count(l => l.ArchivedUtc != null);
        var sensitive = links.Count(l => l.DeletedUtc == null && (l.PasswordHash != null || l.UsageLimit != null));
        var tenantsCount = await db.Tenants.AsNoTracking().CountAsync(t => t.EnvironmentId == env, cancellationToken);
        var apps = db.LinkApplications.AsNoTracking().Where(a => a.EnvironmentId == env);
        if (tenantFilter.HasValue) apps = apps.Where(a => a.TenantId == tenantFilter.Value);
        var applications = await apps.CountAsync(cancellationToken);
        var consumersQuery = db.LinkApiConsumers.AsNoTracking().Where(c => c.EnvironmentId == env && c.RevokedUtc == null);
        if (tenantFilter.HasValue) consumersQuery = consumersQuery.Where(c => c.TenantId == tenantFilter.Value);
        var consumers = await consumersQuery.CountAsync(cancellationToken);
        var consumersActive = await consumersQuery.CountAsync(c => c.IsActive && (c.ExpiresUtc == null || c.ExpiresUtc > now), cancellationToken);
        var dashboardUsageQuery = db.LinkApiConsumerUsage.AsNoTracking()
            .Where(u => u.EnvironmentId == env && u.HourUtc >= now.AddHours(-24));
        if (tenantFilter.HasValue)
        {
            var tenantConsumers = db.LinkApiConsumers.AsNoTracking()
                .Where(c => c.EnvironmentId == env && c.TenantId == tenantFilter.Value)
                .Select(c => c.Id);
            dashboardUsageQuery = dashboardUsageQuery.Where(u => tenantConsumers.Contains(u.ConsumerId));
        }
        var apiRequests = await dashboardUsageQuery.SumAsync(u => (long?)u.Requests, cancellationToken) ?? 0L;
        var domainsQuery = db.LinkDomains.AsNoTracking().Where(d => d.EnvironmentId == env && d.DeletedUtc == null);
        if (tenantFilter.HasValue) domainsQuery = domainsQuery.Where(d => d.TenantId == tenantFilter.Value);
        var domains = await domainsQuery.CountAsync(cancellationToken);
        var since30 = DateTime.UtcNow.Date.AddDays(-30);
        var dailyQuery = db.LinkDailyStatistics.AsNoTracking().Where(s => s.EnvironmentId == env && s.DayUtc >= since30);
        if (tenantFilter.HasValue) dailyQuery = dailyQuery.Where(s => s.TenantId == tenantFilter.Value);
        var traffic = await dailyQuery.SumAsync(s => (long?)s.Clicks, cancellationToken) ?? 0L;
        var campaignsQuery = db.LinkCampaigns.AsNoTracking().Where(c => c.EnvironmentId == env);
        if (tenantFilter.HasValue) campaignsQuery = campaignsQuery.Where(c => c.TenantId == tenantFilter.Value);
        var campaignsTotal = await campaignsQuery.CountAsync(cancellationToken);
        var campaignsActive = await campaignsQuery.CountAsync(c => c.Status == "Active", cancellationToken);
        var conversionsQuery = db.LinkGoalConversions.AsNoTracking().Where(c => c.EnvironmentId == env && c.OccurredUtc >= since30);
        if (tenantFilter.HasValue) conversionsQuery = conversionsQuery.Where(c => c.TenantId == tenantFilter.Value);
        var conversions = await conversionsQuery.CountAsync(cancellationToken);
        var destinationsQuery = db.LinkDestinations.AsNoTracking().Where(d => links.Select(l => l.Id).Contains(d.LinkId));
        var destinationIds = await destinationsQuery.Select(d => d.Id).ToListAsync(cancellationToken);
        var healthStates = await db.LinkDestinationHealthStates.AsNoTracking().Where(h => destinationIds.Contains(h.DestinationId)).ToListAsync(cancellationToken);
        var healthy = healthStates.Count(h => h.Status == "Healthy");
        var unhealthy = healthStates.Count(h => h.Status == "Unhealthy");
        var unknown = destinationIds.Count - healthy - unhealthy;
        var deliveriesQuery = db.LinkWebhookDeliveries.AsNoTracking().Where(d => d.EnvironmentId == env);
        if (tenantFilter.HasValue) deliveriesQuery = deliveriesQuery.Where(d => d.TenantId == tenantFilter.Value);
        var failedWebhooks = await deliveriesQuery.CountAsync(d => d.Status == "DeadLettered", cancellationToken);
        var pendingWebhooks = await deliveriesQuery.CountAsync(d => d.Status == "Pending" || d.Status == "Retrying", cancellationToken);
        var notificationsQuery = db.LinkNotifications.AsNoTracking().Where(n => n.EnvironmentId == env);
        if (tenantFilter.HasValue) notificationsQuery = notificationsQuery.Where(n => n.TenantId == tenantFilter.Value);
        var notificationFailures = await notificationsQuery.CountAsync(n => n.Status == "DeadLettered" || n.Status == "Failed", cancellationToken);
        var reportsQuery = db.LinkScheduledReports.AsNoTracking().Where(r => r.EnvironmentId == env && r.Enabled && !r.Paused);
        if (tenantFilter.HasValue) reportsQuery = reportsQuery.Where(r => r.TenantId == tenantFilter.Value);
        var activeReports = await reportsQuery.CountAsync(cancellationToken);
        var reportRunsQuery = db.LinkScheduledReportRuns.AsNoTracking().Where(r => r.EnvironmentId == env && r.StartedUtc >= since30);
        if (tenantFilter.HasValue) reportRunsQuery = reportRunsQuery.Where(r => r.TenantId == tenantFilter.Value);
        var reportRuns = await reportRunsQuery.CountAsync(cancellationToken);
        var analyticsQuery = db.LinkClickEvents.AsNoTracking().Where(e => e.EnvironmentId == env && e.OccurredUtc >= since30);
        if (tenantFilter.HasValue) analyticsQuery = analyticsQuery.Where(e => e.TenantId == tenantFilter.Value);
        var analyticsCount = await analyticsQuery.CountAsync(cancellationToken);
        var nodes = await db.ProxyNodes.AsNoTracking().Where(n => n.EnvironmentId == env).ToListAsync(cancellationToken);
        var nodesHealthy = nodes.Count(n => n.Enabled && n.LastSeenUtc >= now.AddMinutes(-10));
        var trafficByTenant = await dailyQuery
            .GroupBy(s => s.TenantId)
            .Select(g => new { TenantId = g.Key, Clicks = g.Sum(x => x.Clicks) })
            .OrderByDescending(x => x.Clicks).Take(20).ToListAsync(cancellationToken);
        var tenantKeys = await db.Tenants.AsNoTracking().Where(t => t.EnvironmentId == env)
            .ToDictionaryAsync(t => t.Id, t => t.ExternalKey, cancellationToken);
        var quotaRows = await BuildQuotaRowsAsync(access, cancellationToken);
        return new LinkEnterpriseDashboardDto(
            env, now, links.Count(l => l.DeletedUtc == null), activeLinks.Count, expiredLinks, archived, sensitive,
            tenantsCount, applications, consumers, consumersActive, apiRequests, domains, traffic, campaignsActive, campaignsTotal,
            conversions, healthy, unhealthy, Math.Max(0, unknown), failedWebhooks, pendingWebhooks, notificationFailures,
            activeReports, reportRuns, analyticsCount, nodes.Count, nodesHealthy,
            trafficByTenant.Select(t => new LinkCampaignBreakdownDto(tenantKeys.GetValueOrDefault(t.TenantId, t.TenantId.ToString("N")[..8]), t.Clicks, 0)).ToList(),
            quotaRows);
    }

    public async Task<LinkQuotaUsageDto> GetUsageAsync(LinkAccessContext access, Guid? tenantId, CancellationToken cancellationToken) =>
        await policies.GetUsageAsync(access, tenantId, cancellationToken);

    private async Task<IReadOnlyList<LinkQuotaUtilizationRow>> BuildQuotaRowsAsync(LinkAccessContext access, CancellationToken cancellationToken)
    {
        var env = access.EnvironmentId;
        var policiesList = await db.LinkEnterprisePolicies.AsNoTracking().Where(p => p.EnvironmentId == env).ToListAsync(cancellationToken);
        var tenantKeys = await db.Tenants.AsNoTracking().Where(t => t.EnvironmentId == env)
            .ToDictionaryAsync(t => t.Id, t => t.ExternalKey, cancellationToken);
        var scopes = new HashSet<Guid?>();
        if (!access.IsTenantScoped) scopes.Add(null);
        if (access.IsTenantScoped) scopes.Add(access.TenantId);
        else
        {
            foreach (var t in await db.Tenants.AsNoTracking().Where(t => t.EnvironmentId == env).Select(t => (Guid?)t.Id).ToListAsync(cancellationToken))
                scopes.Add(t);
        }
        var rows = new List<LinkQuotaUtilizationRow>();
        foreach (var scope in scopes)
        {
            var effective = policiesList.Any(p => p.TenantId == scope) || scope is null
                ? LinkEnterprisePolicyService.Map(policiesList.FirstOrDefault(p => p.TenantId == scope) ?? new LinkEnterprisePolicyRecord { EnvironmentId = env })
                : await policies.GetEffectivePolicyAsync(env, scope, cancellationToken);
            var links = db.Links.AsNoTracking().Where(l => l.EnvironmentId == env && l.DeletedUtc == null);
            if (scope.HasValue) links = links.Where(l => l.TenantId == scope.Value);
            var active = await links.CountAsync(cancellationToken);
            var consumers = db.LinkApiConsumers.AsNoTracking().Where(c => c.EnvironmentId == env && c.TenantId == scope && c.RevokedUtc == null);
            var consumerCount = await consumers.CountAsync(cancellationToken);
            var scopeUsage = db.LinkApiConsumerUsage.AsNoTracking()
                .Where(u => u.EnvironmentId == env && u.HourUtc >= DateTime.UtcNow.AddHours(-24));
            if (scope.HasValue)
            {
                var scopeConsumers = db.LinkApiConsumers.AsNoTracking()
                    .Where(c => c.EnvironmentId == env && c.TenantId == scope.Value).Select(c => c.Id);
                scopeUsage = scopeUsage.Where(u => scopeConsumers.Contains(u.ConsumerId));
            }
            var apiRequests = await scopeUsage.SumAsync(u => (long?)u.Requests, cancellationToken) ?? 0L;
            var webhooks = db.LinkWebhookSubscriptions.AsNoTracking().Where(w => w.EnvironmentId == env && w.TenantId == scope);
            var webhookCount = await webhooks.CountAsync(cancellationToken);
            rows.Add(new LinkQuotaUtilizationRow(scope,
                scope.HasValue ? tenantKeys.GetValueOrDefault(scope.Value, scope.Value.ToString("N")[..8]) : "Environment",
                active, effective.MaxActiveLinks, consumerCount, apiRequests, webhookCount, effective.MaxWebhooks));
        }
        return rows;
    }
}



public sealed class LinkAutomationService(
    TaraDbContext db,
    LinkTenantStore tenants,
    LinkEventPublisher events,
    IConfiguration configuration)
{
    public async Task<LinkAutomationRunResultDto> RunOnceAsync(Guid environmentId, CancellationToken cancellationToken)
    {
        await tenants.EnsureEnvironmentAsync(environmentId, cancellationToken);
        var now = DateTime.UtcNow;
        var expiringWindowHours = Math.Clamp(configuration.GetValue("Tara:Link:Automation:ExpiringWindowHours", 72), 1, 24 * 30);
        var inactiveDays = Math.Clamp(configuration.GetValue("Tara:Link:Automation:InactiveDays", 30), 1, 3650);
        var archiveExpiredDays = configuration.GetValue("Tara:Link:Automation:ArchiveExpiredAfterDays", 0);
        var autoQuarantine = configuration.GetValue("Tara:Link:Automation:AutoQuarantineViolations", false);
        var expiredDisabled = 0;
        var expiringNotified = 0;
        var archived = 0;
        var policyViolations = 0;
        var quarantined = 0;
        var inactive = 0;

        var links = await db.Links.Include(l => l.Destinations).Where(l => l.EnvironmentId == environmentId && l.DeletedUtc == null).ToListAsync(cancellationToken);
        var policies = await db.LinkEnterprisePolicies.AsNoTracking().Where(p => p.EnvironmentId == environmentId).ToListAsync(cancellationToken);
        foreach (var link in links)
        {
            var effective = MergePolicies(environmentId, link.TenantId, policies);
            if (!effective.ServiceEnabled) continue;

            if (link.IsEnabled && link.ValidUntilUtc.HasValue && link.ValidUntilUtc <= now)
            {
                link.IsEnabled = false;
                link.UpdatedUtc = now;
                link.UpdatedBy = "system:automation";
                expiredDisabled++;
                await events.PublishAsync(environmentId, link.TenantId, LinkEventCatalog.LinkExpired, link.Id,
                    new { linkId = link.Id, slug = link.Slug, expiredUtc = link.ValidUntilUtc }, null, "system:automation", cancellationToken);
            }
            if (link.IsEnabled && link.ValidUntilUtc.HasValue && link.ValidUntilUtc > now &&
                link.ValidUntilUtc <= now.AddHours(expiringWindowHours))
            {
                if (await TryClaimInboxAsync(environmentId, $"{link.Id:N}:{now:yyyyMMddHH}", "expiring", cancellationToken))
                {
                    expiringNotified++;
                    await events.PublishAsync(environmentId, link.TenantId, "tara.link.expiring", link.Id,
                        new { linkId = link.Id, slug = link.Slug, expiresUtc = link.ValidUntilUtc }, null, "system:automation", cancellationToken);
                }
            }
            if (archiveExpiredDays > 0 && link.ArchivedUtc is null && !link.IsEnabled &&
                link.ValidUntilUtc.HasValue && link.ValidUntilUtc <= now.AddDays(-archiveExpiredDays))
            {
                link.ArchivedUtc = now;
                link.UpdatedUtc = now;
                link.UpdatedBy = "system:automation";
                archived++;
                await events.PublishAsync(environmentId, link.TenantId, "tara.link.archived", link.Id,
                    new { linkId = link.Id, slug = link.Slug }, null, "system:automation", cancellationToken);
            }
            // Inactive link identification (report-only; no destructive action).
            var inactiveCutoff = now.AddDays(-inactiveDays);
            if (link.IsEnabled && link.ArchivedUtc is null &&
                ((link.LastAccessedUtc.HasValue && link.LastAccessedUtc < inactiveCutoff) ||
                 (!link.LastAccessedUtc.HasValue && link.CreatedUtc < inactiveCutoff)))
            {
                inactive++;
            }
            // Policy violation detection for destination domains and redirect status.
            var violation = DetectPolicyViolation(link, effective);
            if (violation is not null)
            {
                policyViolations++;
                if (autoQuarantine && link.IsEnabled && !link.IsQuarantined)
                {
                    link.IsQuarantined = true;
                    link.QuarantinedUtc = now;
                    link.QuarantinedBy = "system:automation";
                    link.QuarantinedReason = $"Enterprise policy violation: {violation}";
                    link.UpdatedUtc = now;
                    link.UpdatedBy = "system:automation";
                    quarantined++;
                    await events.PublishAsync(environmentId, link.TenantId, LinkEventCatalog.LinkQuarantined, link.Id,
                        new { linkId = link.Id, slug = link.Slug, reason = link.QuarantinedReason }, null, "system:automation", cancellationToken);
                }
            }
        }
        await db.SaveChangesAsync(cancellationToken);
        return new LinkAutomationRunResultDto(environmentId, now, expiredDisabled, expiringNotified, archived, policyViolations, quarantined, inactive);
    }

    public async Task<IReadOnlyList<LinkInactiveLinkDto>> ListInactiveLinksAsync(LinkAccessContext access, int days, CancellationToken cancellationToken)
    {
        await tenants.EnsureEnvironmentAsync(access.EnvironmentId, cancellationToken);
        var cutoff = DateTime.UtcNow.AddDays(-Math.Clamp(days, 1, 3650));
        var query = tenants.ScopeLinks(db.Links.AsNoTracking(), access)
            .Where(l => l.EnvironmentId == access.EnvironmentId && l.DeletedUtc == null && l.IsEnabled && l.ArchivedUtc == null &&
                        ((l.LastAccessedUtc != null && l.LastAccessedUtc < cutoff) ||
                         (l.LastAccessedUtc == null && l.CreatedUtc < cutoff)));
        return await query
            .OrderBy(l => l.LastAccessedUtc ?? l.CreatedUtc).Take(500)
            .Select(l => new LinkInactiveLinkDto(l.Id, l.Title, l.Slug, l.LastAccessedUtc, l.CreatedUtc))
            .ToListAsync(cancellationToken);
    }

    private async Task<bool> TryClaimInboxAsync(Guid environmentId, string key, string handler, CancellationToken cancellationToken)
    {
        var bytes = System.Security.Cryptography.MD5.HashData(System.Text.Encoding.UTF8.GetBytes($"{handler}:{key}"));
        var eventId = new Guid(bytes);
        if (await db.LinkEventInbox.AnyAsync(i => i.EnvironmentId == environmentId && i.EventId == eventId && i.Handler == handler, cancellationToken))
            return false;
        db.LinkEventInbox.Add(new LinkEventInboxRecord
        {
            Id = Guid.NewGuid(), EnvironmentId = environmentId, EventId = eventId, Handler = handler, ProcessedUtc = DateTime.UtcNow,
        });
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    private static LinkEnterprisePolicyDto MergePolicies(Guid environmentId, Guid tenantId, List<LinkEnterprisePolicyRecord> rows)
    {
        var env = rows.FirstOrDefault(p => p.TenantId is null);
        var tenant = rows.FirstOrDefault(p => p.TenantId == tenantId);
        if (env is null && tenant is null)
            return new LinkEnterprisePolicyDto(Guid.Empty, environmentId, tenantId, null, true, null, null, null, null, null, null, null,
                null, null, null, null, null, null, [], [], [], [], null, null, DateTime.UtcNow, DateTime.UtcNow, "system", null, null);
        static int? Min(int? a, int? b) => a.HasValue && b.HasValue ? Math.Min(a!.Value, b!.Value) : a ?? b;
        static long? MinLong(long? a, long? b) => a.HasValue && b.HasValue ? Math.Min(a!.Value, b!.Value) : a ?? b;
        var envAllowed = LinkEnterpriseJson.ReadStringList(env?.AllowedDestinationDomainsJson);
        var tenAllowed = LinkEnterpriseJson.ReadStringList(tenant?.AllowedDestinationDomainsJson);
        var allowed = envAllowed.Count > 0 && tenAllowed.Count > 0
            ? tenAllowed.Intersect(envAllowed, StringComparer.OrdinalIgnoreCase).ToList()
            : (tenAllowed.Count > 0 ? tenAllowed : envAllowed);
        var blocked = LinkEnterpriseJson.ReadStringList(env?.BlockedDestinationDomainsJson)
            .Concat(LinkEnterpriseJson.ReadStringList(tenant?.BlockedDestinationDomainsJson))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var envCodes = LinkEnterpriseJson.Deserialize<List<int>>(env?.AllowedRedirectStatusCodesJson, []);
        var tenCodes = LinkEnterpriseJson.Deserialize<List<int>>(tenant?.AllowedRedirectStatusCodesJson, []);
        var codes = envCodes.Count > 0 && tenCodes.Count > 0
            ? tenCodes.Intersect(envCodes).ToList()
            : (tenCodes.Count > 0 ? tenCodes : envCodes);
        var envFeatures = LinkEnterpriseJson.ReadStringList(env?.AllowedFeaturesJson);
        var tenFeatures = LinkEnterpriseJson.ReadStringList(tenant?.AllowedFeaturesJson);
        var features = envFeatures.Count > 0 && tenFeatures.Count > 0
            ? tenFeatures.Intersect(envFeatures, StringComparer.OrdinalIgnoreCase).ToList()
            : (tenFeatures.Count > 0 ? tenFeatures : envFeatures);
        return new LinkEnterprisePolicyDto(tenant?.Id ?? env?.Id ?? Guid.Empty, environmentId, tenantId, tenant?.Name ?? env?.Name,
            (env?.ServiceEnabled ?? true) && (tenant?.ServiceEnabled ?? true), tenant?.DefaultDomainId ?? env?.DefaultDomainId,
            tenant?.DefaultExpirationDays ?? env?.DefaultExpirationDays, Min(tenant?.MaxActiveLinks, env?.MaxActiveLinks),
            Min(tenant?.MaxLinksPerMinute, env?.MaxLinksPerMinute), Min(tenant?.MaxCustomDomains, env?.MaxCustomDomains),
            Min(tenant?.MaxBulkImportRows, env?.MaxBulkImportRows), Min(tenant?.ApiRequestsPerMinute, env?.ApiRequestsPerMinute),
            Min(tenant?.QrGenerationsPerMonth, env?.QrGenerationsPerMonth), Min(tenant?.AnalyticsExportsPerMonth, env?.AnalyticsExportsPerMonth),
            Min(tenant?.MaxWebhooks, env?.MaxWebhooks), Min(tenant?.MaxDestinationsPerLink, env?.MaxDestinationsPerLink),
            Min(tenant?.MaxRulesPerLink, env?.MaxRulesPerLink), Min(tenant?.MaxLinkLifetimeDays, env?.MaxLinkLifetimeDays),
            allowed, blocked, codes, features,
            MinLong(tenant?.AnalyticsEventsPerDay, env?.AnalyticsEventsPerDay), Min(tenant?.AnalyticsRetentionDays, env?.AnalyticsRetentionDays),
            env?.CreatedUtc ?? tenant?.CreatedUtc ?? DateTime.UtcNow, DateTime.UtcNow, tenant?.CreatedBy ?? env?.CreatedBy ?? "system", null, null);
    }

    private static string? DetectPolicyViolation(LinkRecord link, LinkEnterprisePolicyDto policy)
    {
        static bool Matches(string host, string pattern) =>
            pattern.StartsWith("*.", StringComparison.Ordinal)
                ? host.EndsWith(pattern[1..], StringComparison.Ordinal)
                : host == pattern || host.EndsWith("." + pattern, StringComparison.Ordinal);
        foreach (var destination in link.Destinations.Where(d => d.IsEnabled))
        {
            if (!Uri.TryCreate(destination.Url, UriKind.Absolute, out var uri)) continue;
            var host = uri.Host.TrimEnd('.').ToLowerInvariant();
            if (policy.AllowedDestinationDomains.Count > 0 && !policy.AllowedDestinationDomains.Any(p => Matches(host, p)))
                return $"destination host {host} not allowed";
            if (policy.BlockedDestinationDomains.Any(p => Matches(host, p)))
                return $"destination host {host} blocked";
        }
        if (policy.AllowedRedirectStatusCodes.Count > 0 && !policy.AllowedRedirectStatusCodes.Contains(link.RedirectType))
            return $"redirect status {link.RedirectType} not allowed";
        return null;
    }
}
