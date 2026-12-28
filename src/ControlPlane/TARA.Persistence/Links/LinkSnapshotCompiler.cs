using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using TARA.Common.Links;
using TARA.Common.Snapshots;
using TARA.Contracts.Links;
using TARA.Persistence.Entities;

namespace TARA.Persistence.Links;

public sealed class LinkSnapshotCompiler(
    TaraDbContext db,
    LinkSettingsService settings,
    IConfiguration? configuration = null)
{
    public async Task<LinkResolverDocument> CompileDocumentAsync(Guid environmentId, CancellationToken cancellationToken)
    {
        if (!await db.Environments.AnyAsync(e => e.Id == environmentId, cancellationToken))
            throw new KeyNotFoundException($"Environment '{environmentId}' was not found.");

        var effective = await settings.GetEffectiveAsync(environmentId, cancellationToken);
        var domains = await db.LinkDomains.AsNoTracking()
            .Where(d => d.EnvironmentId == environmentId && d.DeletedUtc == null)
            .OrderBy(d => d.Host)
            .ToListAsync(cancellationToken);
        var domainIds = domains.Select(d => d.Id).ToHashSet();

        var enterprisePolicies = await db.LinkEnterprisePolicies.AsNoTracking()
            .Where(p => p.EnvironmentId == environmentId)
            .ToListAsync(cancellationToken);
        var environmentDisabled = enterprisePolicies.Any(p => p.TenantId == null && !p.ServiceEnabled);
        var disabledTenantIds = enterprisePolicies.Where(p => p.TenantId != null && !p.ServiceEnabled)
            .Select(p => p.TenantId!.Value).ToHashSet();
        var links = await db.Links.AsNoTracking()
            .Where(l => l.EnvironmentId == environmentId && l.DeletedUtc == null && !l.IsQuarantined)
            .Include(l => l.Destinations)
            .OrderBy(l => l.DomainId).ThenBy(l => l.Slug)
            .ToListAsync(cancellationToken);
        if (environmentDisabled) links.Clear();
        else if (disabledTenantIds.Count > 0) links.RemoveAll(l => disabledTenantIds.Contains(l.TenantId));
        var linkIds = links.Select(l => l.Id).ToList();
        var rules = await db.LinkRoutingRules.AsNoTracking()
            .Where(r => r.EnvironmentId == environmentId && linkIds.Contains(r.LinkId))
            .OrderBy(r => r.Priority).ThenBy(r => r.Id)
            .ToListAsync(cancellationToken);
        var experiments = await db.LinkExperiments.AsNoTracking()
            .Where(e => e.EnvironmentId == environmentId && linkIds.Contains(e.LinkId))
            .Include(e => e.Variants)
            .OrderByDescending(e => e.UpdatedUtc)
            .ToListAsync(cancellationToken);
        var policies = await db.LinkHealthCheckPolicies.AsNoTracking()
            .Where(p => p.EnvironmentId == environmentId)
            .ToListAsync(cancellationToken);
        var policyMap = policies.ToDictionary(p => p.Id);
        var destinationIds = links.SelectMany(l => l.Destinations.Select(d => d.Id)).ToList();
        var states = await db.LinkDestinationHealthStates.AsNoTracking()
            .Where(h => destinationIds.Contains(h.DestinationId))
            .ToListAsync(cancellationToken);
        var stateMap = states.ToDictionary(s => s.DestinationId);

        var rulesByLink = rules.GroupBy(r => r.LinkId).ToDictionary(g => g.Key, g => g.ToList());
        var experimentsByLink = experiments.GroupBy(e => e.LinkId).ToDictionary(g => g.Key, g => g.ToList());

        var resolverDomains = domains.Select(d => new LinkResolverDomain(
            d.Id,
            d.Host,
            d.TenantId,
            d.Enabled,
            string.Equals(d.VerificationStatus, "Verified", StringComparison.Ordinal),
            d.RedirectStatusCodeOverride ?? effective.ExpiredStatusCode,
            d.RateLimitPerMinute ?? effective.RateLimitPerMinute,
            effective.DefaultRedirectStatus)).ToList();

        var resolverLinks = new List<LinkResolverLink>();
        foreach (var link in links)
        {
            if (!domainIds.Contains(link.DomainId))
                continue;
            var primary = link.Destinations.FirstOrDefault(d => d.IsPrimary) ?? link.Destinations.FirstOrDefault(d => d.IsEnabled);
            if (primary is null || string.IsNullOrWhiteSpace(primary.Url))
                continue;

            var policy = LinkService.ParsePolicy(link.QueryPolicyJson);
            var accessPolicy = LinkSecurityService.ParseAccessPolicy(link.AccessPolicyJson);

            var resolverDestinations = link.Destinations
                .OrderBy(d => d.Priority).ThenBy(d => d.CreatedUtc)
                .Select(d =>
                {
                    stateMap.TryGetValue(d.Id, out var state);
                    LinkResolverDestinationHealth? health = null;
                    if (d.HealthCheckPolicyId is { } policyId && policyMap.TryGetValue(policyId, out var hp))
                    {
                        var validFor = Math.Max(hp.IntervalSeconds * 3, 30);
                        health = new LinkResolverDestinationHealth(
                            state?.Status ?? LinkHealthStatuses.Unknown,
                            state?.LastCheckedUtc,
                            validFor);
                    }
                    return new LinkResolverDestination(
                        d.Id,
                        string.IsNullOrWhiteSpace(d.Name) ? (d.Label ?? "Destination") : d.Name,
                        d.Url,
                        d.Priority,
                        d.Weight,
                        d.IsEnabled,
                        d.IsDefault,
                        d.IsFallback,
                        d.IsPrimary,
                        d.ValidFromUtc,
                        d.ValidUntilUtc,
                        d.HealthCheckPolicyId is not null,
                        health);
                }).ToList();

            var resolverRules = new List<LinkResolverRoutingRule>();
            if (rulesByLink.TryGetValue(link.Id, out var linkRules))
            {
                foreach (var rule in linkRules)
                {
                    if (!link.Destinations.Any(d => d.Id == rule.TargetDestinationId))
                        throw new LinkValidationException([$"Routing rule '{rule.Name}' references a missing destination."]);
                    resolverRules.Add(new LinkResolverRoutingRule(
                        rule.Id,
                        rule.Name,
                        rule.Priority,
                        rule.IsEnabled,
                        rule.StartUtc,
                        rule.EndUtc,
                        LinkRoutingRuleService.ParseConditions(rule.ConditionsJson),
                        rule.TargetDestinationId));
                }
            }

            LinkResolverExperiment? resolverExperiment = null;
            if (experimentsByLink.TryGetValue(link.Id, out var linkExperiments))
            {
                var selectedExperiment = linkExperiments.FirstOrDefault(e =>
                    e.Status == "Running" || (e.Status == "Completed" && e.WinnerVariantId != null));
                if (selectedExperiment is not null)
                {
                    if (selectedExperiment.Variants.Any(v => !link.Destinations.Any(d => d.Id == v.DestinationId)))
                        throw new LinkValidationException([$"Experiment '{selectedExperiment.Name}' references a missing destination."]);
                    resolverExperiment = new LinkResolverExperiment(
                        selectedExperiment.Id,
                        selectedExperiment.Name,
                        selectedExperiment.Status,
                        selectedExperiment.StartUtc,
                        selectedExperiment.EndUtc,
                        selectedExperiment.Metric,
                        selectedExperiment.WinnerVariantId,
                        selectedExperiment.Salt,
                        selectedExperiment.Variants.OrderBy(v => v.Id).Select(v =>
                            new LinkResolverExperimentVariant(v.Id, v.Name, v.DestinationId, v.Weight, v.IsControl, v.IsEnabled)).ToList());
                }
            }

            var nonLegacyRouting =
                link.Destinations.Count > 1 ||
                link.RoutingAlgorithm != LinkRoutingAlgorithms.Priority ||
                link.RoutingHealthAware ||
                link.RoutingRequireHealthy ||
                link.ManualDestinationId.HasValue ||
                resolverRules.Count > 0 ||
                resolverExperiment is not null ||
                link.Destinations.Any(d => d.HealthCheckPolicyId is not null && link.RoutingHealthAware || !d.IsPrimary || d.IsFallback || !d.IsEnabled);

            resolverLinks.Add(new LinkResolverLink(
                link.Id,
                link.DomainId,
                link.TenantId,
                link.Slug,
                primary.Url,
                link.RedirectType,
                link.IsEnabled,
                link.IsPermanent,
                link.ValidFromUtc,
                link.ValidUntilUtc,
                new LinkResolverQueryPolicy(
                    policy.Mode,
                    policy.AllowedParams.ToList(),
                    new Dictionary<string, string>(policy.FixedParams, StringComparer.Ordinal),
                    policy.Utm is null
                        ? null
                        : new LinkUtmDto(policy.Utm.Source, policy.Utm.Medium, policy.Utm.Campaign, policy.Utm.Term, policy.Utm.Content, policy.Utm.Override)),
                link.CategoryId,
                HasPassword: link.PasswordHash is not null,
                PasswordUpdatedTicks: link.PasswordUpdatedUtc?.Ticks ?? 0,
                UsageLimit: link.UsageLimit ?? 0,
                UsedCount: link.UsedCount,
                AccessPolicy: MapAccessPolicy(accessPolicy),
                RateLimitPerMinute: link.RateLimitPerMinute ?? 0,
                RateLimitDistributed: link.RateLimitDistributed,
                RateLimitFailOpen: link.RateLimitFailOpen,
                Destinations: nonLegacyRouting ? resolverDestinations : null,
                RoutingPolicy: nonLegacyRouting
                    ? new LinkResolverRoutingPolicy(
                        link.RoutingAlgorithm,
                        link.RoutingHealthAware,
                        link.RoutingRequireHealthy,
                        link.ManualDestinationId,
                        resolverRules.Count > 0 ? resolverRules : null,
                        resolverExperiment)
                    : null));
        }

        var reserved = effective.ReservedSlugs
            .Concat(LinkSlugRules.DefaultReservedSlugs)
            .Select(s => s.Trim().ToLowerInvariant())
            .Where(s => s.Length > 0)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(s => s, StringComparer.Ordinal)
            .ToList();
        var allowedHeaders = configuration?.GetSection("Tara:Link:Routing:AllowedHeaders").Get<string[]>();
        var resolverSettings = new LinkResolverSettings(
            reserved,
            allowedHeaders is { Length: > 0 } ? allowedHeaders : null);
        return new LinkResolverDocument(environmentId, resolverDomains, resolverLinks, resolverSettings);
    }

    private static LinkResolverAccessPolicy? MapAccessPolicy(LinkAccessPolicyDto policy)
    {
        var hasRules =
            policy.AllowedCidrs is { Count: > 0 } ||
            policy.DeniedCidrs is { Count: > 0 } ||
            policy.AllowedCountries is { Count: > 0 } ||
            policy.DeniedCountries is { Count: > 0 } ||
            policy.AllowedDevices is { Count: > 0 } ||
            policy.DeniedDevices is { Count: > 0 } ||
            policy.AllowedBrowsers is { Count: > 0 } ||
            policy.DeniedBrowsers is { Count: > 0 } ||
            policy.AllowedOperatingSystems is { Count: > 0 } ||
            policy.DeniedOperatingSystems is { Count: > 0 } ||
            policy.BlockBots;
        if (!hasRules)
            return null;
        return new LinkResolverAccessPolicy(
            policy.AllowedCidrs,
            policy.DeniedCidrs,
            policy.AllowedCountries,
            policy.DeniedCountries,
            policy.AllowedDevices,
            policy.DeniedDevices,
            policy.AllowedBrowsers,
            policy.DeniedBrowsers,
            policy.AllowedOperatingSystems,
            policy.DeniedOperatingSystems,
            policy.BlockBots);
    }

    public static LinkResolverDocument EmptyDocument(Guid environmentId) =>
        new(
            environmentId,
            [],
            [],
            new LinkResolverSettings(LinkSlugRules.DefaultReservedSlugs.OrderBy(s => s, StringComparer.Ordinal).ToList()));

    public static LinkSnapshotEnvelope CreateEnvelope(Guid environmentId, int version, LinkResolverDocument? document = null)
    {
        var doc = document ?? EmptyDocument(environmentId);
        return LinkSnapshotSerializer.CreateEnvelope(
            version,
            LinkSnapshotSerializer.CurrentSchemaVersion,
            doc,
            DateTime.UtcNow);
    }

    public static async Task WriteAsync(
        LinkSnapshotEnvelope envelope,
        CancellationToken cancellationToken = default,
        string proxyAppFolderName = "TARA.Proxy.Host")
    {
        var path = LinkLkgPaths.GetLinksFilePath(proxyAppFolderName);
        await TARA.Common.IO.AtomicFile.WriteAllTextAsync(
            path,
            LinkSnapshotSerializer.Serialize(envelope),
            cancellationToken);
    }
}
