using System.Collections.Concurrent;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TARA.Common.Links;
using TARA.Contracts.Links;
using TARA.Persistence.Entities;

namespace TARA.Persistence.Links;

public sealed class LinkEnterprisePolicyService(
    TaraDbContext db,
    LinkTenantStore tenants,
    LinkEventPublisher events)
{
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> Gates = new(StringComparer.Ordinal);

    public static SemaphoreSlim GetGate(Guid environmentId, Guid? tenantId) =>
        Gates.GetOrAdd($"{environmentId:N}:{tenantId?.ToString("N") ?? "env"}", _ => new SemaphoreSlim(1, 1));

    /// <summary>
    /// Serializes hard-quota check + mutation across Management API processes when SQL Server is used
    /// (sp_getapplock in a transaction). Process-local semaphore fallback is used only for non-SQL test providers.
    /// </summary>
    public Task<T> ExecuteWithQuotaLockAsync<T>(Guid environmentId, Guid? tenantId, Func<Task<T>> action, CancellationToken cancellationToken, int lockTimeoutMs = 15_000) =>
        LinkSqlCoordination.ExecuteWithAppLockAsync(db, $"tara-link-quota:{environmentId:N}:{tenantId?.ToString("N") ?? "env"}", action, cancellationToken, lockTimeoutMs);

    public Task ExecuteWithQuotaLockAsync(Guid environmentId, Guid? tenantId, Func<Task> action, CancellationToken cancellationToken, int lockTimeoutMs = 15_000) =>
        LinkSqlCoordination.ExecuteWithAppLockAsync(db, $"tara-link-quota:{environmentId:N}:{tenantId?.ToString("N") ?? "env"}", action, cancellationToken, lockTimeoutMs);

    public Task ExecuteWithResourceLockAsync<T>(string resource, Func<Task<T>> action, CancellationToken cancellationToken, int lockTimeoutMs = 15_000) =>
        LinkSqlCoordination.ExecuteWithAppLockAsync(db, resource, action, cancellationToken, lockTimeoutMs);

    public static string CurrentEtag(LinkEnterprisePolicyRecord row) =>
        LinkEtag.Format(LinkEtag.Compute(row.RowVersion, row.UpdatedUtc, row.Id));

    public async Task<IReadOnlyList<LinkEnterprisePolicyDto>> ListPoliciesAsync(LinkAccessContext access, CancellationToken cancellationToken)
    {
        await tenants.EnsureEnvironmentAsync(access.EnvironmentId, cancellationToken);
        var query = db.LinkEnterprisePolicies.AsNoTracking().Where(p => p.EnvironmentId == access.EnvironmentId);
        if (access.IsTenantScoped)
            query = query.Where(p => p.TenantId == null || p.TenantId == access.TenantId);
        var rows = await query.OrderBy(p => p.TenantId == null ? 0 : 1).ThenBy(p => p.Name).ToListAsync(cancellationToken);
        return rows.Select(Map).ToList();
    }

    public async Task<LinkEnterprisePolicyDto> GetPolicyAsync(LinkAccessContext access, Guid policyId, CancellationToken cancellationToken)
    {
        var row = await db.LinkEnterprisePolicies.AsNoTracking().FirstOrDefaultAsync(
            p => p.Id == policyId && p.EnvironmentId == access.EnvironmentId, cancellationToken)
            ?? throw new LinkNotFoundException("Enterprise policy was not found.");
        if (access.IsTenantScoped && row.TenantId is not null && row.TenantId != access.TenantId)
            throw new LinkNotFoundException("Enterprise policy was not found.");
        return Map(row);
    }

    public async Task<LinkEnterprisePolicyDto> CreatePolicyAsync(LinkAccessContext access, SaveLinkEnterprisePolicyRequest request, CancellationToken cancellationToken)
    {
        await tenants.EnsureEnvironmentAsync(access.EnvironmentId, cancellationToken);
        var tenantId = access.IsTenantScoped ? access.TenantId : request.TenantId;
        if (request.TenantId.HasValue && access.IsTenantScoped && request.TenantId != access.TenantId)
            throw new LinkForbiddenException("Cross-tenant enterprise policy is not allowed.");
        if (tenantId.HasValue)
        {
            var exists = await db.Tenants.AsNoTracking().AnyAsync(t =>
                t.EnvironmentId == access.EnvironmentId && t.Id == tenantId.Value, cancellationToken);
            if (!exists) throw new LinkNotFoundException("Tenant was not found.");
        }
        ValidateRequest(request);
        var duplicate = await db.LinkEnterprisePolicies.AnyAsync(p =>
            p.EnvironmentId == access.EnvironmentId && p.TenantId == tenantId, cancellationToken);
        if (duplicate) throw new LinkConflictException("A policy already exists for this scope; update it instead.", "enterprise_policy_scope_conflict");
        var now = DateTime.UtcNow;
        var row = new LinkEnterprisePolicyRecord
        {
            Id = Guid.NewGuid(),
            EnvironmentId = access.EnvironmentId,
            TenantId = tenantId,
            CreatedUtc = now,
            CreatedBy = access.Actor,
            UpdatedUtc = now,
            UpdatedBy = access.Actor,
        };
        Apply(row, request);
        db.LinkEnterprisePolicies.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        await events.PublishAccessAsync(access, "tara.link.enterprise_policy.created", tenantId, null,
            new { policyId = row.Id, tenantId, scope = tenantId is null ? "environment" : "tenant" }, cancellationToken);
        return await GetPolicyAsync(access, row.Id, cancellationToken);
    }

    public async Task<LinkEnterprisePolicyDto> UpdatePolicyAsync(LinkAccessContext access, Guid policyId, SaveLinkEnterprisePolicyRequest request, string? ifMatch, CancellationToken cancellationToken)
    {
        var row = await db.LinkEnterprisePolicies.FirstOrDefaultAsync(
            p => p.Id == policyId && p.EnvironmentId == access.EnvironmentId, cancellationToken)
            ?? throw new LinkNotFoundException("Enterprise policy was not found.");
        if (access.IsTenantScoped && row.TenantId is not null && row.TenantId != access.TenantId)
            throw new LinkNotFoundException("Enterprise policy was not found.");
        LinkEtag.EnsureIfMatch(ifMatch, CurrentEtag(row));
        if (request.TenantId.HasValue && request.TenantId != row.TenantId)
            throw new LinkValidationException(["Policy tenant scope cannot be changed; create a separate policy."]);
        ValidateRequest(request);
        Apply(row, request);
        row.UpdatedUtc = DateTime.UtcNow;
        row.UpdatedBy = access.Actor;
        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            throw new LinkPreconditionFailedException("The enterprise policy was modified by another request.");
        }
        await events.PublishAccessAsync(access, "tara.link.enterprise_policy.updated", row.TenantId, null,
            new { policyId = row.Id, tenantId = row.TenantId }, cancellationToken);
        return await GetPolicyAsync(access, row.Id, cancellationToken);
    }

    public async Task DeletePolicyAsync(LinkAccessContext access, Guid policyId, string? ifMatch, CancellationToken cancellationToken)
    {
        var row = await db.LinkEnterprisePolicies.FirstOrDefaultAsync(
            p => p.Id == policyId && p.EnvironmentId == access.EnvironmentId, cancellationToken)
            ?? throw new LinkNotFoundException("Enterprise policy was not found.");
        if (access.IsTenantScoped && row.TenantId is not null && row.TenantId != access.TenantId)
            throw new LinkNotFoundException("Enterprise policy was not found.");
        LinkEtag.EnsureIfMatch(ifMatch, CurrentEtag(row));
        db.LinkEnterprisePolicies.Remove(row);
        await db.SaveChangesAsync(cancellationToken);
        await events.PublishAccessAsync(access, "tara.link.enterprise_policy.deleted", row.TenantId, null,
            new { policyId, tenantId = row.TenantId }, cancellationToken);
    }

    public async Task<LinkEnterprisePolicyDto> GetEffectivePolicyAsync(Guid environmentId, Guid? tenantId, CancellationToken cancellationToken)
    {
        var rows = await db.LinkEnterprisePolicies.AsNoTracking()
            .Where(p => p.EnvironmentId == environmentId && (p.TenantId == null || p.TenantId == tenantId))
            .ToListAsync(cancellationToken);
        var env = rows.FirstOrDefault(p => p.TenantId is null);
        var tenant = tenantId.HasValue ? rows.FirstOrDefault(p => p.TenantId == tenantId) : null;
        if (env is null && tenant is null)
            return new LinkEnterprisePolicyDto(Guid.Empty, environmentId, tenantId, null, true, null, null, null, null, null,
                null, null, null, null, null, null, null, null, [], [], [], [], null, null, DateTime.UtcNow, DateTime.UtcNow, "system", null, null);
        return Merge(environmentId, tenantId, env, tenant);
    }

    public async Task<LinkEnterprisePolicyDto> GetEffectiveForAccessAsync(LinkAccessContext access, Guid? tenantId, CancellationToken cancellationToken)
    {
        await tenants.EnsureEnvironmentAsync(access.EnvironmentId, cancellationToken);
        var effectiveTenant = access.IsTenantScoped ? access.TenantId : tenantId;
        return await GetEffectivePolicyAsync(access.EnvironmentId, effectiveTenant, cancellationToken);
    }

    public async Task<CreateLinkRequest> ApplyCreateDefaultsAsync(LinkAccessContext access, CreateLinkRequest request, CancellationToken cancellationToken)
    {
        var effective = await GetEffectiveForAccessAsync(access, request.TenantId, cancellationToken);
        var domainId = request.DomainId ?? effective.DefaultDomainId;
        var until = request.ValidUntilUtc;
        if (until is null && effective.DefaultExpirationDays is > 0)
            until = (request.ValidFromUtc ?? DateTime.UtcNow).AddDays(effective.DefaultExpirationDays.Value);
        return request with { DomainId = domainId, ValidUntilUtc = until };
    }

    public async Task EnsureCanCreateLinkAsync(LinkAccessContext access, CreateLinkRequest request, CancellationToken cancellationToken)
    {
        var effective = await GetEffectiveForAccessAsync(access, request.TenantId, cancellationToken);
        if (!effective.ServiceEnabled)
            throw new LinkForbiddenException("Link service is disabled for this tenant by enterprise policy.");
        ValidateRedirectType(effective, request.RedirectType);
        ValidateDestinationPolicy(effective, request.DestinationUrl);
        ValidateLifetime(effective, request.ValidFromUtc ?? DateTime.UtcNow, request.ValidUntilUtc);

        var tenantId = access.IsTenantScoped ? access.TenantId : request.TenantId;
        var linksQuery = db.Links.AsNoTracking().Where(l => l.EnvironmentId == access.EnvironmentId && l.DeletedUtc == null);
        if (tenantId.HasValue) linksQuery = linksQuery.Where(l => l.TenantId == tenantId.Value);
        var activeLinks = await linksQuery.CountAsync(cancellationToken);
        if (effective.MaxActiveLinks is { } maxLinks && activeLinks >= maxLinks)
        {
            await PublishQuotaExceededAsync(access, tenantId, "max_active_links", maxLinks, activeLinks, cancellationToken);
            throw new LinkQuotaExceededException("max_active_links", maxLinks, activeLinks);
        }
        if (effective.MaxLinksPerMinute is { } perMinute)
        {
            var period = Truncate(DateTime.UtcNow, TimeSpan.FromMinutes(1));
            var current = await GetCounterAsync(access.EnvironmentId, tenantId, "links_created", period, cancellationToken);
            if (current >= perMinute)
            {
                await PublishQuotaExceededAsync(access, tenantId, "max_links_per_minute", perMinute, (int)current, cancellationToken);
                throw new LinkQuotaExceededException("max_links_per_minute", perMinute, (int)current, rateLimited: true);
            }
        }
    }

    public async Task RecordLinkCreatedAsync(LinkAccessContext access, Guid? tenantId, CancellationToken cancellationToken)
    {
        var period = Truncate(DateTime.UtcNow, TimeSpan.FromMinutes(1));
        await IncrementCounterAsync(access.EnvironmentId, access.IsTenantScoped ? access.TenantId : tenantId, "links_created", period, 1, cancellationToken);
    }

    public async Task EnsureLinkUpdateAsync(LinkAccessContext access, Guid linkTenantId, DateTime? currentValidFrom, UpdateLinkRequest request, CancellationToken cancellationToken)
    {
        var effective = await GetEffectivePolicyAsync(access.EnvironmentId, linkTenantId, cancellationToken);
        if (!effective.ServiceEnabled)
            throw new LinkForbiddenException("Link service is disabled for this tenant by enterprise policy.");
        if (request.RedirectType.HasValue) ValidateRedirectType(effective, request.RedirectType.Value);
        if (request.DestinationUrl is not null) ValidateDestinationPolicy(effective, request.DestinationUrl);
        if (request.ClearValidUntil)
        {
            // no lifetime bound
        }
        else if (request.ValidUntilUtc.HasValue)
            ValidateLifetime(effective, request.ValidFromUtc ?? currentValidFrom ?? DateTime.UtcNow, request.ValidUntilUtc);
    }

    public async Task EnsureDestinationAllowedAsync(LinkAccessContext access, Guid tenantId, string destinationUrl, int? redirectType, string? featureKey, CancellationToken cancellationToken)
    {
        var effective = await GetEffectivePolicyAsync(access.EnvironmentId, tenantId, cancellationToken);
        if (!effective.ServiceEnabled)
            throw new LinkForbiddenException("Link service is disabled for this tenant by enterprise policy.");
        if (redirectType.HasValue) ValidateRedirectType(effective, redirectType.Value);
        ValidateDestinationPolicy(effective, destinationUrl);
        ValidateFeature(effective, featureKey);
    }

    public async Task EnsureCustomDomainAllowedAsync(LinkAccessContext access, Guid? tenantId, CancellationToken cancellationToken)
    {
        var effective = await GetEffectiveForAccessAsync(access, tenantId, cancellationToken);
        if (effective.MaxCustomDomains is not { } max) return;
        var query = db.LinkDomains.AsNoTracking().Where(d => d.EnvironmentId == access.EnvironmentId && d.DeletedUtc == null);
        if (access.IsTenantScoped) query = query.Where(d => d.TenantId == access.TenantId);
        var count = await query.CountAsync(cancellationToken);
        if (count >= max)
        {
            await PublishQuotaExceededAsync(access, access.IsTenantScoped ? access.TenantId : tenantId, "max_custom_domains", max, count, cancellationToken);
            throw new LinkQuotaExceededException("max_custom_domains", max, count);
        }
    }

    public async Task<int> GetMaxDestinationsAsync(Guid environmentId, Guid? tenantId, CancellationToken cancellationToken)
    {
        var effective = await GetEffectivePolicyAsync(environmentId, tenantId, cancellationToken);
        return effective.MaxDestinationsPerLink ?? LinkDestinationService.MaxDestinationsPerLink;
    }

    public async Task<int> GetMaxRulesAsync(Guid environmentId, Guid? tenantId, CancellationToken cancellationToken)
    {
        var effective = await GetEffectivePolicyAsync(environmentId, tenantId, cancellationToken);
        return effective.MaxRulesPerLink ?? LinkRoutingRuleService.MaxRulesPerLink;
    }

    public async Task<int?> GetMaxWebhooksAsync(Guid environmentId, Guid? tenantId, CancellationToken cancellationToken) =>
        (await GetEffectivePolicyAsync(environmentId, tenantId, cancellationToken)).MaxWebhooks;

    public async Task<string?> GetMaxBulkImportRowsErrorAsync(Guid environmentId, Guid? tenantId, int rows, CancellationToken cancellationToken)
    {
        var effective = await GetEffectivePolicyAsync(environmentId, tenantId, cancellationToken);
        if (effective.MaxBulkImportRows is { } max && rows > max)
            return $"Bulk import rows ({rows}) exceed enterprise policy limit ({max}).";
        return null;
    }

    public async Task EnsureFeatureAllowedAsync(Guid environmentId, Guid? tenantId, string featureKey, CancellationToken cancellationToken)
    {
        var effective = await GetEffectivePolicyAsync(environmentId, tenantId, cancellationToken);
        ValidateFeature(effective, featureKey);
    }

    public async Task ConsumeMonthlyQuotaAsync(
        Guid environmentId, Guid? tenantId, string counterType, int limit, string quotaName, CancellationToken cancellationToken)
    {
        var period = new DateTime(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        await LinkSqlCoordination.ExecuteWithAppLockAsync(db,
            $"tara-link-quota-monthly:{environmentId:N}:{tenantId?.ToString("N") ?? "env"}:{counterType}:{period:yyyyMM}",
            async () =>
            {
                var row = await db.LinkQuotaCounters.FirstOrDefaultAsync(c => c.EnvironmentId == environmentId && c.TenantId == tenantId &&
                    c.CounterType == counterType && c.PeriodStartUtc == period, cancellationToken);
                if (row is null)
                {
                    row = new LinkQuotaCounterRecord
                    {
                        Id = Guid.NewGuid(), EnvironmentId = environmentId, TenantId = tenantId,
                        CounterType = counterType, PeriodStartUtc = period, Value = 0,
                    };
                    db.LinkQuotaCounters.Add(row);
                }
                if (row.Value >= limit)
                    throw new LinkQuotaExceededException(quotaName, limit, (int)row.Value);
                row.Value += 1;
                await db.SaveChangesAsync(cancellationToken);
            }, cancellationToken);
    }

    public async Task<LinkQuotaUsageDto> GetUsageAsync(LinkAccessContext access, Guid? tenantId, CancellationToken cancellationToken)
    {
        await tenants.EnsureEnvironmentAsync(access.EnvironmentId, cancellationToken);
        var effectiveTenant = access.IsTenantScoped ? access.TenantId : tenantId;
        var effective = await GetEffectivePolicyAsync(access.EnvironmentId, effectiveTenant, cancellationToken);
        var linksQuery = db.Links.AsNoTracking().Where(l => l.EnvironmentId == access.EnvironmentId && l.DeletedUtc == null);
        if (effectiveTenant.HasValue) linksQuery = linksQuery.Where(l => l.TenantId == effectiveTenant.Value);
        var activeLinks = await linksQuery.CountAsync(cancellationToken);
        var minute = Truncate(DateTime.UtcNow, TimeSpan.FromMinutes(1));
        var linksLastMinute = (int)await GetCounterAsync(access.EnvironmentId, effectiveTenant, "links_created", minute, cancellationToken);
        var domainsQuery = db.LinkDomains.AsNoTracking().Where(d => d.EnvironmentId == access.EnvironmentId && d.DeletedUtc == null);
        if (effectiveTenant.HasValue) domainsQuery = domainsQuery.Where(d => d.TenantId == effectiveTenant.Value);
        var customDomains = await domainsQuery.CountAsync(cancellationToken);
        var webhookQuery = db.LinkWebhookSubscriptions.AsNoTracking().Where(w => w.EnvironmentId == access.EnvironmentId);
        if (effectiveTenant.HasValue) webhookQuery = webhookQuery.Where(w => w.TenantId == effectiveTenant.Value);
        var webhooks = await webhookQuery.CountAsync(cancellationToken);
        var consumerQuery = db.LinkApiConsumers.AsNoTracking().Where(c => c.EnvironmentId == access.EnvironmentId && c.RevokedUtc == null);
        if (effectiveTenant.HasValue) consumerQuery = consumerQuery.Where(c => c.TenantId == effectiveTenant.Value);
        var consumers = await consumerQuery.CountAsync(cancellationToken);
        var since = DateTime.UtcNow.AddDays(-1);
        var usageQuery = db.LinkApiConsumerUsage.AsNoTracking()
            .Where(u => u.EnvironmentId == access.EnvironmentId && u.HourUtc >= since);
        if (effectiveTenant.HasValue)
        {
            var tenantConsumerIds = db.LinkApiConsumers.AsNoTracking()
                .Where(c => c.EnvironmentId == access.EnvironmentId && c.TenantId == effectiveTenant.Value)
                .Select(c => c.Id);
            usageQuery = usageQuery.Where(u => tenantConsumerIds.Contains(u.ConsumerId));
        }
        var apiRequests = await usageQuery.SumAsync(u => (long?)u.Requests, cancellationToken) ?? 0L;
        var analyticsQuery = db.LinkClickEvents.AsNoTracking()
            .Where(e => e.EnvironmentId == access.EnvironmentId && e.OccurredUtc >= since);
        if (effectiveTenant.HasValue) analyticsQuery = analyticsQuery.Where(e => e.TenantId == effectiveTenant.Value);
        var analytics = await analyticsQuery.CountAsync(cancellationToken);
        var utilization = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["activeLinks"] = $"{activeLinks}/{effective.MaxActiveLinks?.ToString() ?? "∞"}",
            ["linksPerMinute"] = $"{linksLastMinute}/{effective.MaxLinksPerMinute?.ToString() ?? "∞"}",
            ["customDomains"] = $"{customDomains}/{effective.MaxCustomDomains?.ToString() ?? "∞"}",
            ["webhooks"] = $"{webhooks}/{effective.MaxWebhooks?.ToString() ?? "∞"}",
            ["apiRequestsPerMinute"] = $"{effective.ApiRequestsPerMinute?.ToString() ?? "∞"}",
            ["analyticsEventsPerDay"] = $"{analytics}/{effective.AnalyticsEventsPerDay?.ToString() ?? "∞"}",
        };
        return new LinkQuotaUsageDto(access.EnvironmentId, effectiveTenant, activeLinks, effective.MaxActiveLinks ?? int.MaxValue,
            linksLastMinute, customDomains, webhooks, consumers, apiRequests, analytics, DateTime.UtcNow, effective, utilization);
    }

    // ---------- Applications / ownership ----------

    public async Task<IReadOnlyList<LinkApplicationDto>> ListApplicationsAsync(LinkAccessContext access, CancellationToken cancellationToken)
    {
        await tenants.EnsureEnvironmentAsync(access.EnvironmentId, cancellationToken);
        var query = db.LinkApplications.AsNoTracking().Where(a => a.EnvironmentId == access.EnvironmentId);
        if (access.IsTenantScoped) query = query.Where(a => a.TenantId == access.TenantId);
        var rows = await query.OrderBy(a => a.Name).ToListAsync(cancellationToken);
        return rows.Select(MapApplication).ToList();
    }

    public async Task<LinkApplicationDto> GetApplicationAsync(LinkAccessContext access, Guid id, CancellationToken cancellationToken)
    {
        var row = await db.LinkApplications.AsNoTracking().FirstOrDefaultAsync(a =>
            a.Id == id && a.EnvironmentId == access.EnvironmentId, cancellationToken)
            ?? throw new LinkNotFoundException("Application was not found.");
        if (access.IsTenantScoped && row.TenantId != access.TenantId) throw new LinkNotFoundException("Application was not found.");
        return MapApplication(row);
    }

    public async Task<LinkApplicationDto> CreateApplicationAsync(LinkAccessContext access, SaveLinkApplicationRequest request, CancellationToken cancellationToken)
    {
        await tenants.EnsureEnvironmentAsync(access.EnvironmentId, cancellationToken);
        var tenant = access.IsTenantScoped
            ? await db.Tenants.AsNoTracking().FirstAsync(t => t.Id == access.TenantId && t.EnvironmentId == access.EnvironmentId, cancellationToken)
            : await tenants.GetOrCreateDefaultTenantAsync(access.EnvironmentId, cancellationToken);
        var name = NormalizeApplicationName(request.Name);
        if (await db.LinkApplications.AnyAsync(a => a.EnvironmentId == access.EnvironmentId && a.TenantId == tenant.Id && a.Name == name, cancellationToken))
            throw new LinkConflictException("An application with this name already exists.", "application_name_conflict");
        await ValidateApplicationRefsAsync(access.EnvironmentId, tenant.Id, request, cancellationToken);
        var now = DateTime.UtcNow;
        var row = new LinkApplicationRecord
        {
            Id = Guid.NewGuid(), EnvironmentId = access.EnvironmentId, TenantId = tenant.Id, Name = name,
            ExternalKey = string.IsNullOrWhiteSpace(request.ExternalKey) ? null : request.ExternalKey.Trim().ToLowerInvariant(),
            Owner = string.IsNullOrWhiteSpace(request.Owner) ? access.Actor : request.Owner.Trim(),
            DefaultDomainId = request.ClearDefaultDomain ? null : request.DefaultDomainId,
            DefaultPolicyId = request.ClearDefaultPolicy ? null : request.DefaultPolicyId,
            CreatedUtc = now, CreatedBy = access.Actor, UpdatedUtc = now, UpdatedBy = access.Actor,
        };
        db.LinkApplications.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        await events.PublishAccessAsync(access, "tara.link.application.created", tenant.Id, null,
            new { applicationId = row.Id, name = row.Name }, cancellationToken);
        return await GetApplicationAsync(access, row.Id, cancellationToken);
    }

    public async Task<LinkApplicationDto> UpdateApplicationAsync(LinkAccessContext access, Guid id, SaveLinkApplicationRequest request, string? ifMatch, CancellationToken cancellationToken)
    {
        var row = await db.LinkApplications.FirstOrDefaultAsync(a => a.Id == id && a.EnvironmentId == access.EnvironmentId, cancellationToken)
            ?? throw new LinkNotFoundException("Application was not found.");
        if (access.IsTenantScoped && row.TenantId != access.TenantId) throw new LinkNotFoundException("Application was not found.");
        LinkEtag.EnsureIfMatch(ifMatch, CurrentApplicationEtag(row));
        var name = NormalizeApplicationName(request.Name);
        if (await db.LinkApplications.AnyAsync(a => a.EnvironmentId == access.EnvironmentId && a.TenantId == row.TenantId && a.Id != id && a.Name == name, cancellationToken))
            throw new LinkConflictException("An application with this name already exists.", "application_name_conflict");
        await ValidateApplicationRefsAsync(access.EnvironmentId, row.TenantId, request, cancellationToken);
        row.Name = name;
        row.ExternalKey = string.IsNullOrWhiteSpace(request.ExternalKey) ? null : request.ExternalKey.Trim().ToLowerInvariant();
        row.Owner = string.IsNullOrWhiteSpace(request.Owner) ? row.Owner : request.Owner.Trim();
        if (request.ClearDefaultDomain) row.DefaultDomainId = null; else if (request.DefaultDomainId.HasValue) row.DefaultDomainId = request.DefaultDomainId;
        if (request.ClearDefaultPolicy) row.DefaultPolicyId = null; else if (request.DefaultPolicyId.HasValue) row.DefaultPolicyId = request.DefaultPolicyId;
        row.UpdatedUtc = DateTime.UtcNow;
        row.UpdatedBy = access.Actor;
        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            throw new LinkPreconditionFailedException("The application was modified by another request.");
        }
        return await GetApplicationAsync(access, id, cancellationToken);
    }

    public async Task DeleteApplicationAsync(LinkAccessContext access, Guid id, string? ifMatch, CancellationToken cancellationToken)
    {
        var row = await db.LinkApplications.FirstOrDefaultAsync(a => a.Id == id && a.EnvironmentId == access.EnvironmentId, cancellationToken)
            ?? throw new LinkNotFoundException("Application was not found.");
        if (access.IsTenantScoped && row.TenantId != access.TenantId) throw new LinkNotFoundException("Application was not found.");
        LinkEtag.EnsureIfMatch(ifMatch, CurrentApplicationEtag(row));
        if (await db.Links.AnyAsync(l => l.ApplicationId == id, cancellationToken))
            throw new LinkConflictException("Application has assigned links; reassign them first.", "application_in_use");
        if (await db.LinkCampaigns.AnyAsync(c => c.ApplicationId == id, cancellationToken))
            throw new LinkConflictException("Application has assigned campaigns; reassign them first.", "application_in_use");
        db.LinkApplications.Remove(row);
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<LinkOwnershipDto> GetOwnershipAsync(LinkAccessContext access, Guid linkId, CancellationToken cancellationToken)
    {
        var link = await tenants.ScopeLinks(db.Links.AsNoTracking(), access)
            .FirstOrDefaultAsync(l => l.Id == linkId, cancellationToken)
            ?? throw new LinkNotFoundException("Link was not found.");
        var appName = link.ApplicationId is null ? null :
            await db.LinkApplications.AsNoTracking().Where(a => a.Id == link.ApplicationId).Select(a => a.Name).FirstOrDefaultAsync(cancellationToken);
        return new LinkOwnershipDto(link.Id, link.ApplicationId, appName, link.Owner,
            LinkEtag.Format(LinkEtag.Compute(link.RowVersion, link.UpdatedUtc, link.Id)));
    }

    public async Task<LinkOwnershipDto> UpdateOwnershipAsync(LinkAccessContext access, Guid linkId, UpdateLinkOwnershipRequest request, string? ifMatch, CancellationToken cancellationToken)
    {
        var link = await tenants.ScopeLinks(db.Links, access).FirstOrDefaultAsync(l => l.Id == linkId && l.DeletedUtc == null, cancellationToken)
            ?? throw new LinkNotFoundException("Link was not found.");
        LinkEtag.EnsureIfMatch(ifMatch, LinkEtag.Compute(link.RowVersion, link.UpdatedUtc, link.Id));
        if (request.ClearApplication)
        {
            link.ApplicationId = null;
        }
        else if (request.ApplicationId.HasValue)
        {
            var app = await db.LinkApplications.AsNoTracking().FirstOrDefaultAsync(a =>
                a.Id == request.ApplicationId.Value && a.EnvironmentId == link.EnvironmentId && a.TenantId == link.TenantId, cancellationToken)
                ?? throw new LinkValidationException(["Application does not belong to this environment/tenant."]);
            link.ApplicationId = app.Id;
        }
        if (request.Owner is not null)
        {
            var owner = request.Owner.Trim();
            if (owner.Length > 128 || owner.Any(char.IsControl))
                throw new LinkValidationException(["Owner must be at most 128 characters without control characters."]);
            link.Owner = owner.Length == 0 ? null : owner;
        }
        link.UpdatedUtc = DateTime.UtcNow;
        link.UpdatedBy = access.Actor;
        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            throw new LinkPreconditionFailedException("The link was modified by another request.");
        }
        await events.PublishAccessAsync(access, "tara.link.updated", link.TenantId, link.Id,
            new { slug = link.Slug, applicationId = link.ApplicationId, owner = link.Owner }, cancellationToken);
        return await GetOwnershipAsync(access, linkId, cancellationToken);
    }

    public async Task<Guid?> GetLinkTenantIdAsync(Guid environmentId, Guid linkId, CancellationToken cancellationToken) =>
        await db.Links.AsNoTracking().Where(l => l.Id == linkId && l.EnvironmentId == environmentId)
            .Select(l => (Guid?)l.TenantId).FirstOrDefaultAsync(cancellationToken);

    private async Task ValidateApplicationRefsAsync(Guid environmentId, Guid tenantId, SaveLinkApplicationRequest request, CancellationToken cancellationToken)
    {
        if (request.DefaultDomainId.HasValue)
        {
            var ok = await db.LinkDomains.AsNoTracking().AnyAsync(d =>
                d.Id == request.DefaultDomainId.Value && d.EnvironmentId == environmentId && d.DeletedUtc == null &&
                (d.TenantId == tenantId || d.TenantId == Guid.Empty), cancellationToken);
            if (!ok) throw new LinkValidationException(["DefaultDomainId was not found for this tenant."]);
        }
        if (request.DefaultPolicyId.HasValue)
        {
            var ok = await db.LinkEnterprisePolicies.AsNoTracking().AnyAsync(p =>
                p.Id == request.DefaultPolicyId.Value && p.EnvironmentId == environmentId &&
                (p.TenantId == null || p.TenantId == tenantId), cancellationToken);
            if (!ok) throw new LinkValidationException(["DefaultPolicyId was not found for this tenant."]);
        }
    }

    private async Task PublishQuotaExceededAsync(LinkAccessContext access, Guid? tenantId, string quota, int limit, int current, CancellationToken cancellationToken)
    {
        await events.PublishAccessAsync(access, LinkEventCatalog.QuotaExceeded, tenantId, null,
            new { quota, limit, current, tenantId }, cancellationToken);
    }

    private async Task<long> GetCounterAsync(Guid environmentId, Guid? tenantId, string counterType, DateTime period, CancellationToken cancellationToken) =>
        await db.LinkQuotaCounters.AsNoTracking()
            .Where(c => c.EnvironmentId == environmentId && c.TenantId == tenantId && c.CounterType == counterType && c.PeriodStartUtc == period)
            .Select(c => c.Value).FirstOrDefaultAsync(cancellationToken);

    private async Task IncrementCounterAsync(Guid environmentId, Guid? tenantId, string counterType, DateTime period, int amount, CancellationToken cancellationToken)
    {
        var row = await db.LinkQuotaCounters.FirstOrDefaultAsync(c => c.EnvironmentId == environmentId && c.TenantId == tenantId &&
            c.CounterType == counterType && c.PeriodStartUtc == period, cancellationToken);
        if (row is null)
        {
            row = new LinkQuotaCounterRecord
            {
                Id = Guid.NewGuid(), EnvironmentId = environmentId, TenantId = tenantId,
                CounterType = counterType, PeriodStartUtc = period, Value = 0,
            };
            db.LinkQuotaCounters.Add(row);
        }
        row.Value += amount;
        await db.SaveChangesAsync(cancellationToken);
    }

    private static DateTime Truncate(DateTime value, TimeSpan interval) =>
        new(value.Ticks - value.Ticks % interval.Ticks, DateTimeKind.Utc);

    private static void ValidateRequest(SaveLinkEnterprisePolicyRequest request)
    {
        var errors = new List<string>();
        if (request.Name is { Length: > 128 } || request.Name?.Any(char.IsControl) == true) errors.Add("Policy name is invalid.");
        foreach (var (name, value) in new (string, int?)[]
                 {
                     ("DefaultExpirationDays", request.DefaultExpirationDays), ("MaxActiveLinks", request.MaxActiveLinks),
                     ("MaxLinksPerMinute", request.MaxLinksPerMinute), ("MaxCustomDomains", request.MaxCustomDomains),
                     ("MaxBulkImportRows", request.MaxBulkImportRows), ("ApiRequestsPerMinute", request.ApiRequestsPerMinute),
                     ("QrGenerationsPerMonth", request.QrGenerationsPerMonth), ("AnalyticsExportsPerMonth", request.AnalyticsExportsPerMonth),
                     ("MaxWebhooks", request.MaxWebhooks), ("MaxDestinationsPerLink", request.MaxDestinationsPerLink),
                     ("MaxRulesPerLink", request.MaxRulesPerLink), ("MaxLinkLifetimeDays", request.MaxLinkLifetimeDays),
                     ("AnalyticsRetentionDays", request.AnalyticsRetentionDays),
                 })
        {
            if (value is < 0 or > 1_000_000) errors.Add($"{name} must be between 0 and 1000000.");
        }
        if (request.AnalyticsEventsPerDay is < 0 or > 1_000_000_000) errors.Add("AnalyticsEventsPerDay is out of range.");
        if (request.AllowedRedirectStatusCodes is { Count: > 0 } codes &&
            codes.Any(c => c is not (301 or 302 or 303 or 307 or 308)))
            errors.Add("AllowedRedirectStatusCodes must contain 301, 302, 303, 307 or 308.");
        if (request.AllowedDestinationDomains is { Count: > 20 } || request.BlockedDestinationDomains is { Count: > 50 })
            errors.Add("Destination domain lists exceed maximum entries.");
        if (request.AllowedFeatures is { Count: > 50 })
            errors.Add("AllowedFeatures exceeds maximum entries.");
        foreach (var domain in (request.AllowedDestinationDomains ?? []).Concat(request.BlockedDestinationDomains ?? []))
        {
            var normalized = domain?.Trim().TrimEnd('.').ToLowerInvariant() ?? string.Empty;
            if (normalized.Length == 0 || normalized.Length > 253 || normalized.Contains('/') || normalized.Contains(' ') || normalized.Any(char.IsControl))
            {
                errors.Add($"Destination domain '{domain}' is invalid.");
                break;
            }
        }
        if (errors.Count > 0) throw new LinkValidationException(errors);
    }

    private static void Apply(LinkEnterprisePolicyRecord row, SaveLinkEnterprisePolicyRequest request)
    {
        row.Name = string.IsNullOrWhiteSpace(request.Name) ? null : request.Name.Trim();
        row.ServiceEnabled = request.ServiceEnabled;
        row.DefaultDomainId = request.ClearDefaultDomain ? null : request.DefaultDomainId;
        row.DefaultExpirationDays = request.ClearDefaultExpiration ? null : request.DefaultExpirationDays;
        row.MaxActiveLinks = request.MaxActiveLinks;
        row.MaxLinksPerMinute = request.MaxLinksPerMinute;
        row.MaxCustomDomains = request.MaxCustomDomains;
        row.MaxBulkImportRows = request.MaxBulkImportRows;
        row.ApiRequestsPerMinute = request.ApiRequestsPerMinute;
        row.QrGenerationsPerMonth = request.QrGenerationsPerMonth;
        row.AnalyticsExportsPerMonth = request.AnalyticsExportsPerMonth;
        row.MaxWebhooks = request.MaxWebhooks;
        row.MaxDestinationsPerLink = request.MaxDestinationsPerLink;
        row.MaxRulesPerLink = request.MaxRulesPerLink;
        row.MaxLinkLifetimeDays = request.MaxLinkLifetimeDays;
        row.AllowedDestinationDomainsJson = LinkEnterpriseJson.Serialize(NormalizeList(request.AllowedDestinationDomains));
        row.BlockedDestinationDomainsJson = LinkEnterpriseJson.Serialize(NormalizeList(request.BlockedDestinationDomains));
        row.AllowedRedirectStatusCodesJson = LinkEnterpriseJson.Serialize((request.AllowedRedirectStatusCodes ?? []).Distinct().ToList());
        row.AllowedFeaturesJson = LinkEnterpriseJson.Serialize(NormalizeList(request.AllowedFeatures));
        row.AnalyticsEventsPerDay = request.AnalyticsEventsPerDay;
        row.AnalyticsRetentionDays = request.AnalyticsRetentionDays;
    }

    private static IReadOnlyList<string> NormalizeList(IReadOnlyList<string>? values) =>
        (values ?? []).Select(v => v?.Trim().ToLowerInvariant() ?? string.Empty).Where(v => v.Length > 0).Distinct().ToList();

    private static LinkEnterprisePolicyDto Merge(Guid environmentId, Guid? tenantId, LinkEnterprisePolicyRecord? env, LinkEnterprisePolicyRecord? tenant)
    {
        static int? MinNullable(int? tenantValue, int? envValue)
        {
            if (tenantValue.HasValue && envValue.HasValue) return Math.Min(tenantValue.Value, envValue.Value);
            return tenantValue ?? envValue;
        }
        static long? MinNullableLong(long? tenantValue, long? envValue)
        {
            if (tenantValue.HasValue && envValue.HasValue) return Math.Min(tenantValue.Value, envValue.Value);
            return tenantValue ?? envValue;
        }
        static IReadOnlyList<string> IntersectStrings(string? tenantJson, string? envJson, bool tenantSet, bool envSet)
        {
            var t = LinkEnterpriseJson.ReadStringList(tenantJson);
            var e = LinkEnterpriseJson.ReadStringList(envJson);
            if (tenantSet && envSet) return t.Intersect(e, StringComparer.OrdinalIgnoreCase).ToList();
            return tenantSet ? t : e;
        }
        var envAllowed = LinkEnterpriseJson.ReadStringList(env?.AllowedDestinationDomainsJson).Count > 0;
        var tenAllowed = LinkEnterpriseJson.ReadStringList(tenant?.AllowedDestinationDomainsJson).Count > 0;
        var envCodes = LinkEnterpriseJson.Deserialize<List<int>>(env?.AllowedRedirectStatusCodesJson, []);
        var tenCodes = LinkEnterpriseJson.Deserialize<List<int>>(tenant?.AllowedRedirectStatusCodesJson, []);
        var envFeatures = LinkEnterpriseJson.ReadStringList(env?.AllowedFeaturesJson);
        var tenFeatures = LinkEnterpriseJson.ReadStringList(tenant?.AllowedFeaturesJson);
        var blocked = LinkEnterpriseJson.ReadStringList(env?.BlockedDestinationDomainsJson)
            .Concat(LinkEnterpriseJson.ReadStringList(tenant?.BlockedDestinationDomainsJson))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        return new LinkEnterprisePolicyDto(
            tenant?.Id ?? env?.Id ?? Guid.Empty,
            environmentId,
            tenantId,
            tenant?.Name ?? env?.Name,
            (env?.ServiceEnabled ?? true) && (tenant?.ServiceEnabled ?? true),
            tenant?.DefaultDomainId ?? env?.DefaultDomainId,
            tenant?.DefaultExpirationDays ?? env?.DefaultExpirationDays,
            MinNullable(tenant?.MaxActiveLinks, env?.MaxActiveLinks),
            MinNullable(tenant?.MaxLinksPerMinute, env?.MaxLinksPerMinute),
            MinNullable(tenant?.MaxCustomDomains, env?.MaxCustomDomains),
            MinNullable(tenant?.MaxBulkImportRows, env?.MaxBulkImportRows),
            MinNullable(tenant?.ApiRequestsPerMinute, env?.ApiRequestsPerMinute),
            MinNullable(tenant?.QrGenerationsPerMonth, env?.QrGenerationsPerMonth),
            MinNullable(tenant?.AnalyticsExportsPerMonth, env?.AnalyticsExportsPerMonth),
            MinNullable(tenant?.MaxWebhooks, env?.MaxWebhooks),
            MinNullable(tenant?.MaxDestinationsPerLink, env?.MaxDestinationsPerLink),
            MinNullable(tenant?.MaxRulesPerLink, env?.MaxRulesPerLink),
            MinNullable(tenant?.MaxLinkLifetimeDays, env?.MaxLinkLifetimeDays),
            tenAllowed || envAllowed ? IntersectStrings(tenant?.AllowedDestinationDomainsJson, env?.AllowedDestinationDomainsJson, tenAllowed, envAllowed) : [],
            blocked,
            tenCodes.Count > 0 && envCodes.Count > 0 ? tenCodes.Intersect(envCodes).ToList() : (tenCodes.Count > 0 ? tenCodes : envCodes),
            tenFeatures.Count > 0 && envFeatures.Count > 0
                ? tenFeatures.Intersect(envFeatures, StringComparer.OrdinalIgnoreCase).ToList()
                : (tenFeatures.Count > 0 ? tenFeatures : envFeatures),
            MinNullableLong(tenant?.AnalyticsEventsPerDay, env?.AnalyticsEventsPerDay),
            MinNullable(tenant?.AnalyticsRetentionDays, env?.AnalyticsRetentionDays),
            env?.CreatedUtc ?? tenant?.CreatedUtc ?? DateTime.UtcNow,
            MaxDate(env?.UpdatedUtc, tenant?.UpdatedUtc),
            tenant?.CreatedBy ?? env?.CreatedBy ?? "system",
            tenant?.UpdatedBy ?? env?.UpdatedBy,
            LinkEtag.Format(LinkEtag.Compute((tenant ?? env)?.RowVersion, (tenant ?? env)?.UpdatedUtc ?? DateTime.UtcNow, (tenant ?? env)?.Id ?? Guid.Empty)));
    }

    private static DateTime MaxDate(DateTime? a, DateTime? b) => a.HasValue && b.HasValue ? (a > b ? a.Value : b.Value) : (a ?? b ?? DateTime.UtcNow);

    private static void ValidateRedirectType(LinkEnterprisePolicyDto effective, int redirectType)
    {
        if (effective.AllowedRedirectStatusCodes.Count > 0 && !effective.AllowedRedirectStatusCodes.Contains(redirectType))
            throw new LinkPolicyException([$"Redirect status {redirectType} is not allowed by enterprise policy."]);
    }

    private static void ValidateDestinationPolicy(LinkEnterprisePolicyDto effective, string? destinationUrl)
    {
        if (!Uri.TryCreate(destinationUrl, UriKind.Absolute, out var uri)) return;
        var host = uri.Host.TrimEnd('.').ToLowerInvariant();
        static bool Matches(string host, string pattern) =>
            pattern.StartsWith("*.", StringComparison.Ordinal)
                ? host.EndsWith(pattern[1..], StringComparison.Ordinal)
                : host == pattern || host.EndsWith("." + pattern, StringComparison.Ordinal);
        if (effective.AllowedDestinationDomains.Count > 0 && !effective.AllowedDestinationDomains.Any(p => Matches(host, p)))
            throw new LinkPolicyException([$"Destination host '{host}' is not in the enterprise allowed destination domains."]);
        if (effective.BlockedDestinationDomains.Any(p => Matches(host, p)))
            throw new LinkPolicyException([$"Destination host '{host}' is blocked by enterprise policy."]);
    }

    private static void ValidateLifetime(LinkEnterprisePolicyDto effective, DateTime startUtc, DateTime? untilUtc)
    {
        if (untilUtc.HasValue && effective.MaxLinkLifetimeDays is { } maxDays && untilUtc.Value - startUtc > TimeSpan.FromDays(maxDays))
            throw new LinkPolicyException([$"Link lifetime exceeds enterprise policy maximum of {maxDays} days."]);
    }

    private static void ValidateFeature(LinkEnterprisePolicyDto effective, string? featureKey)
    {
        if (string.IsNullOrWhiteSpace(featureKey) || effective.AllowedFeatures.Count == 0) return;
        if (!effective.AllowedFeatures.Contains(featureKey, StringComparer.OrdinalIgnoreCase))
            throw new LinkPolicyException([$"Feature '{featureKey}' is not allowed by enterprise policy."]);
    }

    private static string NormalizeApplicationName(string? name)
    {
        var value = name?.Trim() ?? string.Empty;
        if (value.Length is 0 or > 128 || value.Any(char.IsControl))
            throw new LinkValidationException(["Application name must be between 1 and 128 characters."]);
        return value;
    }

    public static LinkEnterprisePolicyDto Map(LinkEnterprisePolicyRecord row) =>
        new(row.Id, row.EnvironmentId, row.TenantId, row.Name, row.ServiceEnabled, row.DefaultDomainId,
            row.DefaultExpirationDays, row.MaxActiveLinks, row.MaxLinksPerMinute, row.MaxCustomDomains, row.MaxBulkImportRows,
            row.ApiRequestsPerMinute, row.QrGenerationsPerMonth, row.AnalyticsExportsPerMonth, row.MaxWebhooks,
            row.MaxDestinationsPerLink, row.MaxRulesPerLink, row.MaxLinkLifetimeDays,
            LinkEnterpriseJson.ReadStringList(row.AllowedDestinationDomainsJson),
            LinkEnterpriseJson.ReadStringList(row.BlockedDestinationDomainsJson),
            LinkEnterpriseJson.Deserialize<List<int>>(row.AllowedRedirectStatusCodesJson, []),
            LinkEnterpriseJson.ReadStringList(row.AllowedFeaturesJson),
            row.AnalyticsEventsPerDay, row.AnalyticsRetentionDays, row.CreatedUtc, row.UpdatedUtc, row.CreatedBy, row.UpdatedBy,
            CurrentEtag(row));

    public static string CurrentApplicationEtag(LinkApplicationRecord row) =>
        LinkEtag.Format(LinkEtag.Compute(row.RowVersion, row.UpdatedUtc, row.Id));

    public static LinkApplicationDto MapApplication(LinkApplicationRecord row) =>
        new(row.Id, row.EnvironmentId, row.TenantId, row.Name, row.ExternalKey, row.Owner, row.DefaultDomainId, row.DefaultPolicyId,
            row.CreatedUtc, row.UpdatedUtc, row.CreatedBy, row.UpdatedBy, CurrentApplicationEtag(row));
}
