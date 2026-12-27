using System.IO.Compression;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using TARA.Contracts.Links;
using TARA.Persistence.Entities;

namespace TARA.Persistence.Links;

public sealed record LinkQrDownload(byte[] Content, string ContentType, string FileName);

/// <summary>QR generation, templates and bulk QR ZIP generation. QR payloads only contain the short URL.</summary>
public sealed partial class LinkQrService(
    TaraDbContext db,
    LinkTenantStore tenants,
    IConfiguration configuration)
{
    public const int MaxBulkQrLinks = 100;
    public const int MaxBulkQrBytes = 64 * 1024 * 1024;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<LinkQrDownload> GenerateForLinkAsync(
        LinkAccessContext access,
        Guid linkId,
        LinkQrOptionsDto? options,
        CancellationToken cancellationToken)
    {
        var link = await FindLinkAsync(access, linkId, cancellationToken);
        var validated = ValidateOptions(options ?? new LinkQrOptionsDto());
        if (validated.Errors.Count > 0)
            throw new LinkValidationException(validated.Errors);
        var rendered = Render(link, validated.Options);
        var fileSlug = SafeFileName(link.Slug);
        return new LinkQrDownload(rendered.Content, rendered.ContentType, $"qr-{fileSlug}.{rendered.FileExtension}");
    }

    public async Task<LinkQrDownload> GenerateBulkZipAsync(
        LinkAccessContext access,
        BulkQrRequest request,
        CancellationToken cancellationToken)
    {
        var ids = request.LinkIds?.Distinct().ToList() ?? [];
        if (ids.Count == 0) throw new LinkValidationException(["At least one linkId is required."]);
        if (ids.Count > MaxBulkQrLinks)
            throw new LinkValidationException([$"At most {MaxBulkQrLinks} links can be exported in one bulk QR ZIP."]);

        await tenants.EnsureEnvironmentAsync(access.EnvironmentId, cancellationToken);
        var links = await tenants.ScopeLinks(db.Links.AsNoTracking(), access)
            .Where(l => ids.Contains(l.Id) && l.DeletedUtc == null)
            .Include(l => l.Domain)
            .ToListAsync(cancellationToken);
        if (links.Count != ids.Count)
            throw new LinkNotFoundException("One or more links were not found in the accessible scope.");

        var validated = ValidateOptions(request.Options ?? new LinkQrOptionsDto());
        if (validated.Errors.Count > 0) throw new LinkValidationException(validated.Errors);

        var linkLookup = links.ToDictionary(l => l.Id);
        using var output = new MemoryStream();
        using (var zip = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
        {
            var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var totalBytes = 0L;
            foreach (var id in ids)
            {
                var link = linkLookup[id];
                var rendered = Render(link, validated.Options);
                totalBytes += rendered.Content.Length;
                if (totalBytes > MaxBulkQrBytes)
                    throw new LinkValidationException(["Bulk QR ZIP output exceeds the 64 MB limit."]);

                var baseName = SafeFileName(link.Slug);
                var name = $"{baseName}.{rendered.FileExtension}";
                var suffix = 1;
                while (!usedNames.Add(name))
                    name = $"{baseName}-{suffix++}.{rendered.FileExtension}";
                var entry = zip.CreateEntry(name, CompressionLevel.Optimal);
                await using var stream = entry.Open();
                await stream.WriteAsync(rendered.Content, cancellationToken);
            }
        }

        return new LinkQrDownload(output.ToArray(), "application/zip", "tara-link-qr.zip");
    }

    public async Task<IReadOnlyList<LinkQrTemplateDto>> ListTemplatesAsync(LinkAccessContext access, CancellationToken cancellationToken)
    {
        await tenants.EnsureEnvironmentAsync(access.EnvironmentId, cancellationToken);
        var query = db.LinkQrTemplates.AsNoTracking().Where(t => t.EnvironmentId == access.EnvironmentId);
        if (access.IsTenantScoped)
            query = query.Where(t => t.TenantId == access.TenantId);
        var rows = await query.OrderBy(t => t.NameNormalized).ToListAsync(cancellationToken);
        return rows.Select(MapTemplate).ToList();
    }

    public async Task<LinkQrTemplateDto> UpsertTemplateAsync(
        LinkAccessContext access,
        Guid? templateId,
        UpsertLinkQrTemplateRequest request,
        string? ifMatch,
        CancellationToken cancellationToken)
    {
        await tenants.EnsureEnvironmentAsync(access.EnvironmentId, cancellationToken);
        var name = request.Name?.Trim() ?? string.Empty;
        if (name.Length is 0 or > 128 || name.Any(char.IsControl))
            throw new LinkValidationException(["Template name must be between 1 and 128 characters."]);
        var validated = ValidateOptions(request.Options);
        if (validated.Errors.Count > 0) throw new LinkValidationException(validated.Errors);

        var tenantId = access.IsTenantScoped ? access.TenantId : null;
        var normalized = name.ToLowerInvariant();
        LinkQrTemplateRecord? row;
        if (templateId.HasValue)
        {
            row = await db.LinkQrTemplates.FirstOrDefaultAsync(
                t => t.Id == templateId.Value && t.EnvironmentId == access.EnvironmentId, cancellationToken)
                ?? throw new LinkNotFoundException("QR template was not found.");
            if (access.IsTenantScoped && row.TenantId != access.TenantId)
                throw new LinkNotFoundException("QR template was not found.");
            if (row.RowVersion.Length > 0)
                LinkEtag.EnsureIfMatch(ifMatch, LinkEtag.Compute(row.RowVersion, row.UpdatedUtc, row.Id));
            var duplicate = await db.LinkQrTemplates.AnyAsync(
                t => t.EnvironmentId == access.EnvironmentId && t.TenantId == tenantId &&
                     t.NameNormalized == normalized && t.Id != row.Id, cancellationToken);
            if (duplicate)
                throw new LinkConflictException("A QR template with this name already exists.", "qr_template_name_conflict");
            row.Name = name;
            row.NameNormalized = normalized;
            row.OptionsJson = JsonSerializer.Serialize(validated.Options, JsonOptions);
            row.UpdatedUtc = DateTime.UtcNow;
            row.UpdatedBy = access.Actor;
        }
        else
        {
            var duplicate = await db.LinkQrTemplates.AnyAsync(
                t => t.EnvironmentId == access.EnvironmentId && t.TenantId == tenantId &&
                     t.NameNormalized == normalized, cancellationToken);
            if (duplicate)
                throw new LinkConflictException("A QR template with this name already exists.", "qr_template_name_conflict");
            row = new LinkQrTemplateRecord
            {
                Id = Guid.NewGuid(),
                EnvironmentId = access.EnvironmentId,
                TenantId = tenantId,
                Name = name,
                NameNormalized = normalized,
                OptionsJson = JsonSerializer.Serialize(validated.Options, JsonOptions),
                CreatedUtc = DateTime.UtcNow,
                CreatedBy = access.Actor,
                UpdatedUtc = DateTime.UtcNow,
                UpdatedBy = access.Actor,
            };
            db.LinkQrTemplates.Add(row);
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            throw new LinkPreconditionFailedException("The template was modified by another request.");
        }

        var saved = await db.LinkQrTemplates.AsNoTracking().FirstAsync(t => t.Id == row.Id, cancellationToken);
        return MapTemplate(saved);
    }

    public async Task DeleteTemplateAsync(
        LinkAccessContext access,
        Guid templateId,
        string? ifMatch,
        CancellationToken cancellationToken)
    {
        var row = await db.LinkQrTemplates.FirstOrDefaultAsync(
            t => t.Id == templateId && t.EnvironmentId == access.EnvironmentId, cancellationToken)
            ?? throw new LinkNotFoundException("QR template was not found.");
        if (access.IsTenantScoped && row.TenantId != access.TenantId)
            throw new LinkNotFoundException("QR template was not found.");
        if (row.RowVersion.Length > 0)
            LinkEtag.EnsureIfMatch(ifMatch, LinkEtag.Compute(row.RowVersion, row.UpdatedUtc, row.Id));
        db.LinkQrTemplates.Remove(row);
        await db.SaveChangesAsync(cancellationToken);
    }

    public (LinkQrOptionsDto Options, IReadOnlyList<string> Errors) ValidateOptions(LinkQrOptionsDto? options)
    {
        options ??= new LinkQrOptionsDto();
        var errors = new List<string>();
        var format = (options.Format ?? "png").Trim().ToLowerInvariant();
        if (format is not ("png" or "svg")) errors.Add("Format must be png or svg.");
        if (options.Size is < 128 or > 2048) errors.Add("Size must be between 128 and 2048 pixels.");
        if (!LinkQrImageRenderer.RgbColor.TryParse(options.ForegroundColor, out _))
            errors.Add("ForegroundColor must be a #RRGGBB color.");
        if (!LinkQrImageRenderer.RgbColor.TryParse(options.BackgroundColor, out _))
            errors.Add("BackgroundColor must be a #RRGGBB color.");
        if (options.QuietZoneModules is < 0 or > 16) errors.Add("QuietZoneModules must be between 0 and 16.");
        var ecc = (options.ErrorCorrectionLevel ?? "M").Trim().ToUpperInvariant();
        if (ecc is not ("L" or "M" or "Q" or "H")) errors.Add("ErrorCorrectionLevel must be L, M, Q or H.");
        if (options.LogoSizePercent is < 10 or > 30) errors.Add("LogoSizePercent must be between 10 and 30.");
        if (!string.IsNullOrWhiteSpace(options.LogoBase64))
        {
            if (!LinkQrImageRenderer.TryDecodeLogo(options.LogoBase64, out _, out var logoError))
                errors.Add(logoError ?? "Logo is invalid.");
        }

        var normalized = options with
        {
            Format = format,
            ForegroundColor = options.ForegroundColor?.Trim().ToUpperInvariant() ?? "#000000",
            BackgroundColor = options.BackgroundColor?.Trim().ToUpperInvariant() ?? "#FFFFFF",
            ErrorCorrectionLevel = ecc,
            LogoBase64 = string.IsNullOrWhiteSpace(options.LogoBase64) ? null : options.LogoBase64.Trim(),
        };
        return (normalized, errors);
    }

    private LinkQrRenderResult Render(LinkRecord link, LinkQrOptionsDto options)
    {
        var scheme = configuration["Tara:Link:PublicScheme"] ?? "https";
        var shortUrl = $"{scheme}://{link.Domain.Host}/{link.Slug}";
        LinkQrImageRenderer.RgbColor.TryParse(options.ForegroundColor, out var fg);
        LinkQrImageRenderer.RgbColor.TryParse(options.BackgroundColor, out var bg);
        LinkQrImageRenderer.TryDecodeLogo(options.LogoBase64, out var logo, out _);
        return LinkQrImageRenderer.Render(shortUrl, options.Format, options.Size, fg, bg,
            options.TransparentBackground, options.QuietZoneModules, options.ErrorCorrectionLevel, logo, options.LogoSizePercent);
    }

    private async Task<LinkRecord> FindLinkAsync(LinkAccessContext access, Guid linkId, CancellationToken cancellationToken)
    {
        await tenants.EnsureEnvironmentAsync(access.EnvironmentId, cancellationToken);
        return await tenants.ScopeLinks(db.Links.AsNoTracking(), access)
                   .Include(l => l.Domain)
                   .FirstOrDefaultAsync(l => l.Id == linkId && l.DeletedUtc == null, cancellationToken)
               ?? throw new LinkNotFoundException("Link was not found.");
    }

    private static LinkQrTemplateDto MapTemplate(LinkQrTemplateRecord row)
    {
        LinkQrOptionsDto options;
        try
        {
            options = JsonSerializer.Deserialize<LinkQrOptionsDto>(row.OptionsJson, JsonOptions) ?? new LinkQrOptionsDto();
        }
        catch (JsonException)
        {
            options = new LinkQrOptionsDto();
        }

        return new LinkQrTemplateDto(
            row.Id,
            row.EnvironmentId,
            row.TenantId,
            row.Name,
            options,
            row.CreatedUtc,
            row.UpdatedUtc,
            row.RowVersion.Length > 0 ? LinkEtag.Format(LinkEtag.Compute(row.RowVersion, row.UpdatedUtc, row.Id)) : null);
    }

    private static string SafeFileName(string value)
    {
        var cleaned = NonFileNameCharacters().Replace(value ?? string.Empty, "-").Trim('-');
        if (cleaned.Length == 0) cleaned = "link";
        return cleaned.Length > 80 ? cleaned[..80] : cleaned;
    }

    [GeneratedRegex("[^a-zA-Z0-9_-]+", RegexOptions.CultureInvariant)]
    private static partial Regex NonFileNameCharacters();
}
