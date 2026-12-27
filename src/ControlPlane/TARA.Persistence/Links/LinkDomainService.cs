using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using TARA.Application.Abstractions;
using TARA.Common.Links;
using TARA.Contracts.Links;
using TARA.Persistence.Entities;

namespace TARA.Persistence.Links;

public sealed class LinkDomainService(
    TaraDbContext db,
    LinkTenantStore tenants,
    LinkSettingsService settings,
    IDnsTxtResolver dnsTxtResolver,
    IOutboxWriter outbox)
{
    private static readonly string[] VerificationMethods = ["DnsTxt", "AdminApproval"];

    public async Task<IReadOnlyList<LinkDomainDto>> ListAsync(LinkAccessContext access, CancellationToken cancellationToken)
    {
        await tenants.EnsureEnvironmentAsync(access.EnvironmentId, cancellationToken);
        var query = tenants.ScopeDomains(db.LinkDomains.AsNoTracking(), access)
            .Where(d => d.DeletedUtc == null);
        var domains = await query.OrderBy(d => d.Host).ToListAsync(cancellationToken);
        var ids = domains.Select(d => d.Id).ToList();
        var counts = await db.Links.AsNoTracking()
            .Where(l => ids.Contains(l.DomainId) && l.DeletedUtc == null)
            .GroupBy(l => l.DomainId)
            .Select(g => new { DomainId = g.Key, Total = g.Count(), Enabled = g.Count(l => l.IsEnabled) })
            .ToDictionaryAsync(x => x.DomainId, cancellationToken);
        var challenges = await db.LinkDomainVerifications.AsNoTracking()
            .Where(v => ids.Contains(v.DomainId) && v.Status == "Pending")
            .OrderByDescending(v => v.CreatedUtc)
            .ToListAsync(cancellationToken);
        var tenantsById = await db.Tenants.AsNoTracking()
            .Where(t => t.EnvironmentId == access.EnvironmentId)
            .ToDictionaryAsync(t => t.Id, t => t.ExternalKey, cancellationToken);

        return domains.Select(d =>
        {
            counts.TryGetValue(d.Id, out var c);
            var challenge = challenges.FirstOrDefault(x => x.DomainId == d.Id);
            return Map(d, tenantsById.GetValueOrDefault(d.TenantId), c?.Total ?? 0, c?.Enabled ?? 0, challenge);
        }).ToList();
    }

    public async Task<LinkDomainDto> GetAsync(LinkAccessContext access, Guid domainId, CancellationToken cancellationToken)
    {
        var domain = await FindAccessibleAsync(access, domainId, cancellationToken);
        return await MapSingleAsync(domain, cancellationToken);
    }

    public async Task<LinkDomainDto> CreateAsync(
        LinkAccessContext access,
        CreateLinkDomainRequest request,
        CancellationToken cancellationToken)
    {
        await tenants.EnsureEnvironmentAsync(access.EnvironmentId, cancellationToken);
        if (!LinkUrlRules.TryNormalizeHost(request.Host, out var host, out var hostError))
            throw new LinkValidationException([hostError ?? "Host is invalid."]);

        var method = NormalizeMethod(request.VerificationMethod);
        if (method == "AdminApproval" && !access.HasPermission(ContractPermissions.DomainsVerify))
            throw new LinkForbiddenException("AdminApproval verification requires links.domains.verify permission.");

        var tenant = await tenants.ResolveForRequestAsync(access.EnvironmentId, access, request.TenantId, cancellationToken);

        var duplicate = await db.LinkDomains.AsNoTracking().AnyAsync(
            d => d.Host == host && d.DeletedUtc == null,
            cancellationToken);
        if (duplicate)
            throw new LinkConflictException("A link domain with this host already exists.", "domain_conflict");

        var now = DateTime.UtcNow;
        var domain = new LinkDomainRecord
        {
            Id = Guid.NewGuid(),
            EnvironmentId = access.EnvironmentId,
            TenantId = tenant.Id,
            Host = host,
            Enabled = true,
            VerificationStatus = "PendingVerification",
            VerificationMethod = method,
            DnsStatus = "Unknown",
            HealthStatus = "Unknown",
            CreatedUtc = now,
            CreatedBy = access.Actor,
            UpdatedUtc = now,
            UpdatedBy = access.Actor,
        };
        db.LinkDomains.Add(domain);
        var challenge = CreateChallenge(domain, method, now);
        db.LinkDomainVerifications.Add(challenge);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
            throw new LinkConflictException("A link domain with this host already exists.", "domain_conflict");
        }

        return await MapSingleAsync(domain, cancellationToken);
    }

    public async Task<LinkDomainDto> UpdateAsync(
        LinkAccessContext access,
        Guid domainId,
        UpdateLinkDomainRequest request,
        string? ifMatch,
        CancellationToken cancellationToken)
    {
        var domain = await FindAccessibleAsync(access, domainId, cancellationToken);
        var currentEtag = LinkEtag.Compute(domain.RowVersion, domain.UpdatedUtc, domain.Id);
        LinkEtag.EnsureIfMatch(ifMatch, currentEtag);

        if (request.CertificateThumbprint is not null && request.CertificateThumbprint.Length > 0 &&
            (!request.CertificateThumbprint.All(Uri.IsHexDigit) ||
             request.CertificateThumbprint.Length is not (40 or 64 or 128)))
        {
            throw new LinkValidationException(["CertificateThumbprint must be 40, 64 or 128 hex characters."]);
        }

        if (request.HealthStatus is not null &&
            request.HealthStatus is not ("Unknown" or "Healthy" or "Degraded" or "Unhealthy"))
        {
            throw new LinkValidationException(["HealthStatus is invalid."]);
        }

        if (request.RedirectStatusCodeOverride is not null && request.RedirectStatusCodeOverride is not (404 or 410))
            throw new LinkValidationException(["RedirectStatusCodeOverride must be 404 or 410."]);
        if (request.RateLimitPerMinute is not null && request.RateLimitPerMinute is < 1 or > 100000)
            throw new LinkValidationException(["RateLimitPerMinute must be between 1 and 100000."]);

        if (request.Enabled == false && (request.IsDefault == true || request.IsDefaultForTenant == true))
            throw new LinkPolicyException(["A disabled domain cannot be the default domain."]);

        var now = DateTime.UtcNow;
        var willBeEnabled = request.Enabled ?? domain.Enabled;
        var willBeDefault = request.IsDefault ?? domain.IsDefault;

        if (willBeDefault && domain.VerificationStatus != "Verified")
            throw new LinkPolicyException(["Only a verified domain can be set as default."]);
        if (willBeDefault && !willBeEnabled)
            throw new LinkPolicyException(["Only an enabled domain can be set as default."]);

        if (request.IsDefault == true && !domain.IsDefault)
        {
            var others = await db.LinkDomains.Where(d =>
                d.EnvironmentId == domain.EnvironmentId && d.Id != domain.Id && d.IsDefault && d.DeletedUtc == null).ToListAsync(cancellationToken);
            foreach (var other in others)
            {
                other.IsDefault = false;
                other.UpdatedUtc = now;
                other.UpdatedBy = access.Actor;
            }
        }

        if (request.IsDefaultForTenant == true && !domain.IsDefaultForTenant)
        {
            if (domain.VerificationStatus != "Verified" || !willBeEnabled)
                throw new LinkPolicyException(["Only a verified enabled domain can be default for a tenant."]);
            var others = await db.LinkDomains.Where(d =>
                d.EnvironmentId == domain.EnvironmentId && d.TenantId == domain.TenantId && d.Id != domain.Id &&
                d.IsDefaultForTenant && d.DeletedUtc == null).ToListAsync(cancellationToken);
            foreach (var other in others)
            {
                other.IsDefaultForTenant = false;
                other.UpdatedUtc = now;
                other.UpdatedBy = access.Actor;
            }
        }

        if (request.Enabled is not null) domain.Enabled = request.Enabled.Value;
        if (request.IsDefault is not null) domain.IsDefault = request.IsDefault.Value;
        if (request.IsDefaultForTenant is not null) domain.IsDefaultForTenant = request.IsDefaultForTenant.Value;
        if (request.ClearRedirectStatusCodeOverride) domain.RedirectStatusCodeOverride = null;
        else if (request.RedirectStatusCodeOverride is not null) domain.RedirectStatusCodeOverride = request.RedirectStatusCodeOverride;
        if (request.RateLimitPerMinute is not null) domain.RateLimitPerMinute = request.RateLimitPerMinute;
        if (request.CertificateThumbprint is not null)
            domain.CertificateThumbprint = request.CertificateThumbprint.Length == 0 ? null : request.CertificateThumbprint.ToUpperInvariant();
        if (request.CertificateExpiresUtc is not null) domain.CertificateExpiresUtc = request.CertificateExpiresUtc;
        if (request.HealthStatus is not null) domain.HealthStatus = request.HealthStatus;
        domain.UpdatedUtc = now;
        domain.UpdatedBy = access.Actor;

        if (domain.VerificationStatus != "Verified" || !domain.Enabled)
        {
            domain.IsDefault = false;
            domain.IsDefaultForTenant = false;
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            throw new LinkPreconditionFailedException("The domain was modified by another request.");
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
            throw new LinkConflictException("Default domain conflict.", "domain_default_conflict");
        }

        return await MapSingleAsync(domain, cancellationToken);
    }

    public async Task DeleteAsync(
        LinkAccessContext access,
        Guid domainId,
        string? ifMatch,
        CancellationToken cancellationToken)
    {
        var domain = await FindAccessibleAsync(access, domainId, cancellationToken);
        var currentEtag = LinkEtag.Compute(domain.RowVersion, domain.UpdatedUtc, domain.Id);
        if (!string.IsNullOrWhiteSpace(ifMatch))
            LinkEtag.EnsureIfMatch(ifMatch, currentEtag);

        var hasLinks = await db.Links.AnyAsync(
            l => l.DomainId == domainId && l.DeletedUtc == null,
            cancellationToken);
        if (hasLinks)
            throw new LinkConflictException("Domain has active or non-deleted links and cannot be deleted.", "domain_has_links");

        var now = DateTime.UtcNow;
        domain.DeletedUtc = now;
        domain.DeletedBy = access.Actor;
        domain.Enabled = false;
        domain.IsDefault = false;
        domain.IsDefaultForTenant = false;
        domain.UpdatedUtc = now;
        domain.UpdatedBy = access.Actor;
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            throw new LinkPreconditionFailedException("The domain was modified by another request.");
        }
    }

    public async Task<LinkDomainDto> VerifyAsync(
        LinkAccessContext access,
        Guid domainId,
        VerifyLinkDomainRequest request,
        CancellationToken cancellationToken)
    {
        if (!access.HasPermission(ContractPermissions.DomainsVerify))
            throw new LinkForbiddenException("links.domains.verify permission is required.");

        var domain = await FindAccessibleAsync(access, domainId, cancellationToken);
        var method = NormalizeMethod(request.Method);
        var now = DateTime.UtcNow;

        if (method == "AdminApproval")
        {
            if (string.IsNullOrWhiteSpace(request.Evidence))
                throw new LinkValidationException(["Evidence is required for AdminApproval verification."]);
            var verification = await db.LinkDomainVerifications
                .Where(v => v.DomainId == domain.Id)
                .OrderByDescending(v => v.CreatedUtc)
                .FirstOrDefaultAsync(cancellationToken);
            if (verification is null)
            {
                verification = CreateChallenge(domain, method, now);
                db.LinkDomainVerifications.Add(verification);
            }

            verification.Method = method;
            verification.Status = "Verified";
            verification.VerifiedUtc = now;
            verification.VerifiedBy = access.Actor;
            verification.Evidence = SensitiveEvidence(request.Evidence);
            domain.VerificationStatus = "Verified";
            domain.VerificationMethod = method;
            domain.UpdatedUtc = now;
            domain.UpdatedBy = access.Actor;
            await db.SaveChangesAsync(cancellationToken);
            await outbox.EnqueueAsync(
                LinkEventTypes.DomainVerified,
                JsonSerializer.Serialize(new { domainId = domain.Id, host = domain.Host, method }),
                cancellationToken);
            return await MapSingleAsync(domain, cancellationToken);
        }

        var wasVerified = domain.VerificationStatus == "Verified";
        LinkDomainVerificationRecord pending;
        if (wasVerified)
        {
            // Re-checking an already verified domain reuses the original verified token and never issues a new challenge.
            pending = await db.LinkDomainVerifications
                .Where(v => v.DomainId == domain.Id && v.Status == "Verified")
                .OrderByDescending(v => v.VerifiedUtc ?? v.CreatedUtc)
                .FirstOrDefaultAsync(cancellationToken)
                ?? throw new LinkConflictException("Verified domain has no verification record.", "verification_missing");
        }
        else
        {
            var existingPending = await db.LinkDomainVerifications
                .Where(v => v.DomainId == domain.Id && v.Status == "Pending")
                .OrderByDescending(v => v.CreatedUtc)
                .ToListAsync(cancellationToken);
            var active = existingPending.FirstOrDefault(v => v.ExpiresUtc is null || v.ExpiresUtc >= now);
            if (active is null)
            {
                foreach (var stale in existingPending.Where(v => v.ExpiresUtc is not null && v.ExpiresUtc < now))
                    stale.Status = "Expired";
                pending = CreateChallenge(domain, "DnsTxt", now);
                db.LinkDomainVerifications.Add(pending);
            }
            else
            {
                pending = active;
            }
        }

        pending.Method = "DnsTxt";
        pending.AttemptedUtc = now;
        var lookup = await dnsTxtResolver.ResolveTxtAsync(pending.RecordName, cancellationToken);
        domain.LastDnsCheckedUtc = now;
        var tokenMatches = lookup.Status == "Ok" &&
                           lookup.Values.Any(v => ValueContainsToken(v, pending.ChallengeToken));
        domain.DnsStatus = lookup.Status switch
        {
            "Ok" when tokenMatches => "Ok",
            "Ok" => "Mismatch",
            "NotFound" => "NotFound",
            "NoData" => "NoData",
            "Timeout" => "Timeout",
            "TemporaryFailure" => "TemporaryFailure",
            _ => "Error",
        };

        var newlyVerified = false;
        if (!wasVerified)
        {
            if (tokenMatches)
            {
                pending.Status = "Verified";
                pending.VerifiedUtc = now;
                pending.VerifiedBy = access.Actor;
                pending.Evidence = "DNS TXT match";
                domain.VerificationStatus = "Verified";
                domain.VerificationMethod = "DnsTxt";
                newlyVerified = true;
            }
            else if (lookup.Status == "Ok")
            {
                pending.Status = "Pending";
                pending.Evidence = "TXT record did not contain challenge token.";
            }
            else
            {
                pending.Status = "Pending";
                pending.Evidence = $"DNS lookup failed: {lookup.Status}";
            }
        }
        else
        {
            // Domain ownership remains verified; current DNS answer is reflected only in DnsStatus/evidence.
            pending.Evidence = tokenMatches ? "DNS TXT match (re-check)" : $"DNS re-check: {domain.DnsStatus}";
        }

        domain.UpdatedUtc = now;
        domain.UpdatedBy = access.Actor;
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            throw new LinkPreconditionFailedException("The domain was modified by another request.");
        }

        if (newlyVerified)
        {
            await outbox.EnqueueAsync(
                LinkEventTypes.DomainVerified,
                JsonSerializer.Serialize(new { domainId = domain.Id, host = domain.Host, method = "DnsTxt" }),
                cancellationToken);
        }

        return await MapSingleAsync(domain, cancellationToken);
    }

    private static bool ValueContainsToken(string value, string token)
    {
        var trimmed = value.Trim();
        if (string.Equals(trimmed, token, StringComparison.Ordinal))
            return true;
        foreach (var part in trimmed.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (string.Equals(part, token, StringComparison.Ordinal))
                return true;
        }

        return false;
    }

    private async Task<LinkDomainRecord> FindAccessibleAsync(
        LinkAccessContext access,
        Guid domainId,
        CancellationToken cancellationToken)
    {
        await tenants.EnsureEnvironmentAsync(access.EnvironmentId, cancellationToken);
        var query = tenants.ScopeDomains(db.LinkDomains, access);
        return await query.FirstOrDefaultAsync(d => d.Id == domainId && d.DeletedUtc == null, cancellationToken)
               ?? throw new LinkNotFoundException("Link domain was not found.");
    }

    private async Task<LinkDomainDto> MapSingleAsync(LinkDomainRecord domain, CancellationToken cancellationToken)
    {
        var total = await db.Links.CountAsync(l => l.DomainId == domain.Id && l.DeletedUtc == null, cancellationToken);
        var enabled = await db.Links.CountAsync(l => l.DomainId == domain.Id && l.DeletedUtc == null && l.IsEnabled, cancellationToken);
        var challenge = await db.LinkDomainVerifications.AsNoTracking()
            .Where(v => v.DomainId == domain.Id && v.Status == "Pending" &&
                        (v.ExpiresUtc == null || v.ExpiresUtc >= DateTime.UtcNow))
            .OrderByDescending(v => v.CreatedUtc)
            .FirstOrDefaultAsync(cancellationToken);
        var tenantKey = await db.Tenants.AsNoTracking()
            .Where(t => t.Id == domain.TenantId)
            .Select(t => t.ExternalKey)
            .FirstOrDefaultAsync(cancellationToken);
        return Map(domain, tenantKey, total, enabled, challenge);
    }

    private static LinkDomainDto Map(
        LinkDomainRecord domain,
        string? tenantKey,
        int linkCount,
        int enabledLinkCount,
        LinkDomainVerificationRecord? challenge) =>
        new(
            domain.Id,
            domain.EnvironmentId,
            domain.TenantId,
            tenantKey,
            domain.Host,
            domain.IsDefault,
            domain.IsDefaultForTenant,
            domain.Enabled,
            domain.VerificationStatus,
            domain.VerificationMethod,
            domain.DnsStatus,
            domain.LastDnsCheckedUtc,
            domain.HealthStatus,
            domain.CertificateThumbprint,
            domain.CertificateExpiresUtc,
            linkCount,
            enabledLinkCount,
            domain.RedirectStatusCodeOverride,
            domain.RateLimitPerMinute,
            challenge?.RecordName,
            challenge?.ChallengeToken,
            domain.CreatedUtc,
            domain.UpdatedUtc,
            LinkEtag.Format(LinkEtag.Compute(domain.RowVersion, domain.UpdatedUtc, domain.Id)));

    private static string NormalizeMethod(string? method)
    {
        var value = VerificationMethods.FirstOrDefault(m => string.Equals(m, method?.Trim(), StringComparison.OrdinalIgnoreCase))
                    ?? throw new LinkValidationException(["VerificationMethod must be DnsTxt or AdminApproval."]);
        return value;
    }

    private static LinkDomainVerificationRecord CreateChallenge(LinkDomainRecord domain, string method, DateTime now)
    {
        var token = "tara-link-verify-" + Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
        return new LinkDomainVerificationRecord
        {
            Id = Guid.NewGuid(),
            DomainId = domain.Id,
            Method = method,
            ChallengeToken = token,
            RecordName = $"_tara-link.{domain.Host}",
            Status = "Pending",
            AttemptedUtc = now,
            CreatedUtc = now,
            ExpiresUtc = now.AddDays(7),
        };
    }

    private static string SensitiveEvidence(string evidence)
    {
        var trimmed = evidence.Trim();
        return trimmed.Length > 1000 ? trimmed[..1000] : trimmed;
    }

    private static class ContractPermissions
    {
        public const string DomainsVerify = TARA.Contracts.Security.LinkPermissions.DomainsVerify;
    }
}

