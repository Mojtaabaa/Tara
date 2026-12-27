using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using TARA.Application.Abstractions;
using TARA.Common.Links;
using TARA.Contracts.Links;
using TARA.Persistence.Entities;

namespace TARA.Persistence.Links;

/// <summary>Environment blocklist and abuse reporting for L2 security moderation.</summary>
public sealed partial class LinkModerationService(
    TaraDbContext db,
    LinkTenantStore tenants,
    IOutboxWriter outbox)
{
    private static readonly string[] AllowedCategories = ["Spam", "Phishing", "Malware", "Copyright", "Other"];
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<IReadOnlyList<LinkBlocklistEntryDto>> ListBlocklistAsync(LinkAccessContext access, CancellationToken cancellationToken)
    {
        await tenants.EnsureEnvironmentAsync(access.EnvironmentId, cancellationToken);
        var query = db.LinkBlocklistEntries.AsNoTracking().Where(b => b.EnvironmentId == access.EnvironmentId);
        var isAdmin = access.IsAdmin && !access.IsTenantScoped;
        if (!isAdmin && access.IsTenantScoped)
            query = query.Where(b => b.TenantId == access.TenantId || b.TenantId == null);
        return (await query.OrderByDescending(b => b.CreatedUtc).ToListAsync(cancellationToken)).Select(MapBlocklist).ToList();
    }

    public async Task<LinkBlocklistEntryDto> AddBlocklistAsync(
        LinkAccessContext access,
        CreateLinkBlocklistEntryRequest request,
        CancellationToken cancellationToken)
    {
        await tenants.EnsureEnvironmentAsync(access.EnvironmentId, cancellationToken);
        var kind = (request.Kind ?? "Domain").Trim();
        if (kind is not ("Domain" or "UrlPrefix"))
            throw new LinkValidationException(["Kind must be Domain or UrlPrefix."]);
        if (kind == "Domain") kind = "Domain";
        else kind = "UrlPrefix";

        var raw = request.Pattern?.Trim() ?? string.Empty;
        string normalized;
        if (kind == "Domain")
        {
            if (!LinkUrlRules.TryNormalizeHost(raw, out normalized, out var error))
                throw new LinkValidationException([error ?? "Invalid domain pattern."]);
        }
        else
        {
            if (raw.Length is 0 or > 512 || !Uri.TryCreate(raw, UriKind.Absolute, out var uri) ||
                uri.Scheme is not ("http" or "https") || uri.UserInfo.Length > 0)
                throw new LinkValidationException(["UrlPrefix must be an absolute http/https URL without credentials."]);
            normalized = uri.AbsoluteUri;
        }

        var tenantId = access.IsTenantScoped ? access.TenantId : request.TenantId;
        if (request.TenantId.HasValue && access.IsTenantScoped && request.TenantId != access.TenantId)
            throw new LinkForbiddenException("Cross-tenant blocklist entry is not allowed.");
        if (tenantId.HasValue)
        {
            var exists = await db.Tenants.AsNoTracking().AnyAsync(
                t => t.EnvironmentId == access.EnvironmentId && t.Id == tenantId.Value, cancellationToken);
            if (!exists) throw new LinkNotFoundException("Tenant was not found.");
        }

        var duplicate = await db.LinkBlocklistEntries.AnyAsync(
            b => b.EnvironmentId == access.EnvironmentId && b.TenantId == tenantId &&
                 b.Kind == kind && b.PatternNormalized == normalized, cancellationToken);
        if (duplicate)
            throw new LinkConflictException("Blocklist entry already exists.", "blocklist_duplicate");

        var reason = string.IsNullOrWhiteSpace(request.Reason) ? null : request.Reason.Trim();
        if (reason is { Length: > 512 } || reason?.Any(char.IsControl) == true)
            throw new LinkValidationException(["Reason must be at most 512 characters."]);

        var row = new LinkBlocklistRecord
        {
            Id = Guid.NewGuid(),
            EnvironmentId = access.EnvironmentId,
            TenantId = tenantId,
            Kind = kind,
            Pattern = raw,
            PatternNormalized = normalized,
            Reason = reason,
            Enabled = true,
            CreatedUtc = DateTime.UtcNow,
            CreatedBy = access.Actor,
        };
        db.LinkBlocklistEntries.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        await EnqueueAsync("tara.link.security.blocklist_added", access.EnvironmentId, tenantId, row.Id, access, cancellationToken);
        return MapBlocklist(row);
    }

    public async Task DeleteBlocklistAsync(LinkAccessContext access, Guid entryId, CancellationToken cancellationToken)
    {
        var query = db.LinkBlocklistEntries.Where(b => b.Id == entryId && b.EnvironmentId == access.EnvironmentId);
        if (access.IsTenantScoped)
            query = query.Where(b => b.TenantId == access.TenantId);
        var row = await query.FirstOrDefaultAsync(cancellationToken)
                  ?? throw new LinkNotFoundException("Blocklist entry was not found.");
        db.LinkBlocklistEntries.Remove(row);
        await db.SaveChangesAsync(cancellationToken);
        await EnqueueAsync("tara.link.security.blocklist_removed", access.EnvironmentId, row.TenantId, row.Id, access, cancellationToken);
    }

    public async Task<IReadOnlyList<LinkAbuseReportDto>> ListAbuseReportsAsync(LinkAccessContext access, CancellationToken cancellationToken)
    {
        await tenants.EnsureEnvironmentAsync(access.EnvironmentId, cancellationToken);
        var query = db.LinkAbuseReports.AsNoTracking().Where(r => r.EnvironmentId == access.EnvironmentId);
        if (access.IsTenantScoped)
        {
            var tenantId = access.TenantId ?? Guid.Empty;
            var linkIds = tenants.ScopeLinks(db.Links.AsNoTracking(), access).Select(l => (Guid?)l.Id);
            query = query.Where(r => r.LinkId != null && linkIds.Contains(r.LinkId));
        }
        return (await query.OrderByDescending(r => r.CreatedUtc).Take(200).ToListAsync(cancellationToken)).Select(MapAbuse).ToList();
    }

    public async Task<LinkAbuseReportDto> CreateAbuseReportAsync(
        LinkAccessContext access,
        CreateLinkAbuseReportRequest request,
        CancellationToken cancellationToken)
    {
        await tenants.EnsureEnvironmentAsync(access.EnvironmentId, cancellationToken);
        var category = string.IsNullOrWhiteSpace(request.Category) ? "Other" : request.Category.Trim();
        if (!AllowedCategories.Contains(category, StringComparer.OrdinalIgnoreCase))
            throw new LinkValidationException(["Category must be Spam, Phishing, Malware, Copyright or Other."]);
        category = AllowedCategories.First(c => string.Equals(c, category, StringComparison.OrdinalIgnoreCase));
        var message = request.Message?.Trim() ?? string.Empty;
        if (message.Length is 0 or > 2000 || message.Any(c => c is < (char)0x20 and not '\n' and not '\r' and not '\t'))
            throw new LinkValidationException(["Message must be between 1 and 2000 characters."]);
        var reportedUrl = string.IsNullOrWhiteSpace(request.ReportedUrl) ? null : request.ReportedUrl.Trim();
        if (reportedUrl is { Length: > 2048 } || reportedUrl?.Any(char.IsControl) == true)
            throw new LinkValidationException(["ReportedUrl is invalid."]);
        if (!request.LinkId.HasValue && reportedUrl is null)
            throw new LinkValidationException(["LinkId or ReportedUrl is required."]);
        if (request.LinkId.HasValue)
        {
            var link = await tenants.ScopeLinks(db.Links.AsNoTracking(), access)
                .FirstOrDefaultAsync(l => l.Id == request.LinkId.Value && l.EnvironmentId == access.EnvironmentId, cancellationToken);
            if (link is null) throw new LinkNotFoundException("Link was not found.");
        }

        var row = new LinkAbuseReportRecord
        {
            Id = Guid.NewGuid(),
            EnvironmentId = access.EnvironmentId,
            LinkId = request.LinkId,
            ReportedUrl = reportedUrl,
            Category = category,
            Message = message,
            Status = "Open",
            CreatedUtc = DateTime.UtcNow,
            ReportedBy = access.Actor,
        };
        db.LinkAbuseReports.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        await EnqueueAsync("tara.link.security.abuse_reported", access.EnvironmentId, null, row.Id, access, cancellationToken);
        return MapAbuse(row);
    }

    public async Task<LinkAbuseReportDto> ResolveAbuseReportAsync(
        LinkAccessContext access,
        Guid reportId,
        ResolveLinkAbuseReportRequest request,
        CancellationToken cancellationToken)
    {
        var query = db.LinkAbuseReports.Where(r => r.Id == reportId && r.EnvironmentId == access.EnvironmentId);
        if (access.IsTenantScoped)
        {
            var linkIds = tenants.ScopeLinks(db.Links.AsNoTracking(), access).Select(l => (Guid?)l.Id);
            query = query.Where(r => r.LinkId != null && linkIds.Contains(r.LinkId));
        }
        var row = await query.FirstOrDefaultAsync(cancellationToken)
                  ?? throw new LinkNotFoundException("Abuse report was not found.");
        var status = string.IsNullOrWhiteSpace(request.Status) ? "Reviewed" : request.Status.Trim();
        if (status is not ("Reviewed" or "Dismissed"))
            throw new LinkValidationException(["Status must be Reviewed or Dismissed."]);
        var note = string.IsNullOrWhiteSpace(request.ResolutionNote) ? null : request.ResolutionNote.Trim();
        if (note is { Length: > 2000 })
            throw new LinkValidationException(["ResolutionNote must be at most 2000 characters."]);
        row.Status = status;
        row.ResolutionNote = note;
        row.ReviewedUtc = DateTime.UtcNow;
        row.ReviewedBy = access.Actor;
        await db.SaveChangesAsync(cancellationToken);
        await EnqueueAsync("tara.link.security.abuse_resolved", access.EnvironmentId, null, row.Id, access, cancellationToken);
        return MapAbuse(row);
    }

    private async Task EnqueueAsync(string eventType, Guid environmentId, Guid? tenantId, Guid targetId, LinkAccessContext access, CancellationToken cancellationToken)
    {
        await outbox.EnqueueAsync(eventType, JsonSerializer.Serialize(new
        {
            environmentId,
            tenantId,
            targetId,
            actor = access.Actor,
            utc = DateTime.UtcNow,
        }, JsonOptions), cancellationToken);
    }

    private static LinkBlocklistEntryDto MapBlocklist(LinkBlocklistRecord row) =>
        new(row.Id, row.EnvironmentId, row.TenantId, row.Kind, row.Pattern, row.Reason, row.Enabled, row.CreatedUtc, row.CreatedBy);

    private static LinkAbuseReportDto MapAbuse(LinkAbuseReportRecord row) =>
        new(row.Id, row.EnvironmentId, row.LinkId, row.ReportedUrl, row.Category, row.Message, row.Status,
            row.ResolutionNote, row.CreatedUtc, row.ReviewedUtc, row.ReviewedBy);
}
