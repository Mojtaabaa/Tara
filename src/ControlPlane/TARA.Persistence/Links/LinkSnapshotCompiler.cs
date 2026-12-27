using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TARA.Common.Links;
using TARA.Common.Snapshots;
using TARA.Contracts.Links;
using TARA.Persistence.Entities;

namespace TARA.Persistence.Links;

public sealed class LinkSnapshotCompiler(TaraDbContext db, LinkSettingsService settings)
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

        var links = await db.Links.AsNoTracking()
            .Where(l => l.EnvironmentId == environmentId && l.DeletedUtc == null)
            .Include(l => l.Destinations)
            .OrderBy(l => l.DomainId).ThenBy(l => l.Slug)
            .ToListAsync(cancellationToken);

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
                link.CategoryId));
        }

        var reserved = effective.ReservedSlugs
            .Concat(LinkSlugRules.DefaultReservedSlugs)
            .Select(s => s.Trim().ToLowerInvariant())
            .Where(s => s.Length > 0)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(s => s, StringComparer.Ordinal)
            .ToList();
        var resolverSettings = new LinkResolverSettings(reserved);
        return new LinkResolverDocument(environmentId, resolverDomains, resolverLinks, resolverSettings);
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
