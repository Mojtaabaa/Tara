using System.Globalization;
using System.Text;
using System.Text.Json;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using TARA.Common.Links;
using TARA.Contracts.Links;
using TARA.Contracts.Security;
using TARA.Persistence.Entities;

namespace TARA.Persistence.Links;

/// <summary>
/// Bounded CSV/Excel import preview + export and background jobs. Passwords/hashes and secrets are never imported or exported.
/// Spreadsheet/CSV formula injection is neutralized on export.
/// </summary>
public sealed class LinkImportExportService(
    TaraDbContext db,
    LinkTenantStore tenants,
    LinkService links)
{
    public const int MaxFileBytes = 2 * 1024 * 1024;
    public const int MaxRows = 2000;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private static readonly string[] ImportColumns =
        ["title", "slug", "host", "destinationurl", "description", "redirecttype", "validfromutc", "validuntilutc", "category"];

    public async Task<LinkImportPreviewDto> PreviewImportAsync(
        LinkAccessContext access,
        byte[] content,
        string fileName,
        CancellationToken cancellationToken)
    {
        await tenants.EnsureEnvironmentAsync(access.EnvironmentId, cancellationToken);
        var parsed = await ParseImportAsync(access, content, fileName, cancellationToken);
        var previews = new List<LinkImportRowPreview>();
        var errors = new List<LinkImportError>();
        var existingSlugs = await LoadExistingSlugsAsync(access, parsed.Rows, cancellationToken);
        foreach (var row in parsed.Rows)
        {
            var rowErrors = ValidateImportRow(access, row, parsed.DomainsByHost);
            if (!row.Valid) rowErrors.Insert(0, row.Error ?? "Invalid row.");
            if (rowErrors.Count == 0 && !string.IsNullOrWhiteSpace(row.Slug) && row.Host is not null &&
                existingSlugs.Contains((row.Host.Trim().ToLowerInvariant(), row.Slug.Trim().ToLowerInvariant())))
                rowErrors.Add("A link with this slug already exists on this domain.");
            var valid = rowErrors.Count == 0;
            previews.Add(new LinkImportRowPreview(
                row.RowNumber, row.Title, row.Slug, row.Host, row.DestinationUrl, valid,
                valid ? null : string.Join(" ", rowErrors)));
            if (!valid)
            {
                foreach (var error in rowErrors)
                    errors.Add(new LinkImportError(row.RowNumber, "row", error));
            }
        }

        return new LinkImportPreviewDto(
            parsed.Rows.Count,
            previews.Count(r => r.Valid),
            previews.Count(r => !r.Valid),
            previews,
            errors);
    }

    public async Task<LinkJobCreatedDto> CreateImportJobAsync(
        LinkAccessContext access,
        byte[] content,
        string fileName,
        string duplicatePolicy,
        CancellationToken cancellationToken)
    {
        if (content.Length == 0 || content.Length > MaxFileBytes)
            throw new LinkValidationException(["Import file must be between 1 byte and 2 MB."]);
        var policy = NormalizeDuplicatePolicy(duplicatePolicy);
        var parsed = await ParseImportAsync(access, content, fileName, cancellationToken);
        if (parsed.Rows.Count > MaxRows)
            throw new LinkValidationException([$"Import file exceeds the {MaxRows} row limit."]);

        var job = new LinkJobRecord
        {
            Id = Guid.NewGuid(),
            EnvironmentId = access.EnvironmentId,
            TenantId = access.IsTenantScoped ? access.TenantId : null,
            JobType = "Import",
            Status = "Pending",
            CreatedBy = access.Actor,
            FileName = SafeFileName(fileName),
            Format = Path.GetExtension(fileName).Trim('.').ToLowerInvariant(),
            DuplicatePolicy = policy,
            Payload = content,
            Total = parsed.Rows.Count,
            CreatedUtc = DateTime.UtcNow,
            ExpiresUtc = DateTime.UtcNow.AddDays(7),
        };
        db.LinkJobs.Add(job);
        await db.SaveChangesAsync(cancellationToken);
        return new LinkJobCreatedDto(job.Id, job.Status);
    }

    public async Task<LinkJobCreatedDto> CreateExportJobAsync(
        LinkAccessContext access,
        LinkExportRequest request,
        CancellationToken cancellationToken)
    {
        var format = (request.Format ?? "csv").Trim().ToLowerInvariant();
        if (format is not ("csv" or "xlsx"))
            throw new LinkValidationException(["Export format must be csv or xlsx."]);
        await tenants.EnsureEnvironmentAsync(access.EnvironmentId, cancellationToken);
        var count = await tenants.ScopeLinks(db.Links.AsNoTracking(), access).CountAsync(cancellationToken);
        var job = new LinkJobRecord
        {
            Id = Guid.NewGuid(),
            EnvironmentId = access.EnvironmentId,
            TenantId = access.IsTenantScoped ? access.TenantId : null,
            JobType = "Export",
            Status = "Pending",
            CreatedBy = access.Actor,
            Format = format,
            Payload = JsonSerializer.SerializeToUtf8Bytes(request, JsonOptions),
            Total = count,
            CreatedUtc = DateTime.UtcNow,
            ExpiresUtc = DateTime.UtcNow.AddDays(7),
        };
        db.LinkJobs.Add(job);
        await db.SaveChangesAsync(cancellationToken);
        return new LinkJobCreatedDto(job.Id, job.Status);
    }

    public async Task<PagedResult<LinkJobDto>> ListJobsAsync(
        LinkAccessContext access,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var safePage = Math.Max(1, page);
        var safeSize = Math.Clamp(pageSize, 1, 100);
        var query = db.LinkJobs.AsNoTracking().Where(j => j.EnvironmentId == access.EnvironmentId);
        if (access.IsTenantScoped)
            query = query.Where(j => j.TenantId == access.TenantId);
        var total = await query.CountAsync(cancellationToken);
        var rows = await query.OrderByDescending(j => j.CreatedUtc).Skip((safePage - 1) * safeSize).Take(safeSize)
            .ToListAsync(cancellationToken);
        return new PagedResult<LinkJobDto>(rows.Select(MapJob).ToList(), safePage, safeSize, total);
    }

    public async Task<LinkJobDto> GetJobAsync(LinkAccessContext access, Guid jobId, CancellationToken cancellationToken)
    {
        var job = await FindJobAsync(access, jobId, cancellationToken)
                  ?? throw new LinkNotFoundException("Job was not found.");
        return MapJob(job);
    }

    public async Task<LinkJobDto> CancelJobAsync(LinkAccessContext access, Guid jobId, CancellationToken cancellationToken)
    {
        var job = await FindJobAsync(access, jobId, cancellationToken, tracking: true)
                  ?? throw new LinkNotFoundException("Job was not found.");
        if (job.Status is "Completed" or "Failed" or "Cancelled")
            return MapJob(job);
        job.CancelRequested = true;
        if (job.Status == "Pending")
        {
            job.Status = "Cancelled";
            job.CompletedUtc = DateTime.UtcNow;
            job.Payload = null;
        }
        await db.SaveChangesAsync(cancellationToken);
        return MapJob(job);
    }

    public async Task<string> GetJobErrorReportAsync(LinkAccessContext access, Guid jobId, CancellationToken cancellationToken)
    {
        var job = await FindJobAsync(access, jobId, cancellationToken)
                  ?? throw new LinkNotFoundException("Job was not found.");
        return string.IsNullOrWhiteSpace(job.ErrorReportJson) ? "[]" : job.ErrorReportJson;
    }

    public async Task<(byte[] Content, string ContentType, string FileName)> GetJobDownloadAsync(
        LinkAccessContext access,
        Guid jobId,
        CancellationToken cancellationToken)
    {
        var job = await FindJobAsync(access, jobId, cancellationToken)
                  ?? throw new LinkNotFoundException("Job was not found.");
        if (job.ResultContent is null || job.ResultContent.Length == 0)
            throw new LinkNotFoundException("Job result is not available.");
        if (job.ExpiresUtc is not null && job.ExpiresUtc < DateTime.UtcNow)
            throw new LinkConflictException("Job result has expired.", "job_expired");
        return (
            job.ResultContent,
            job.ResultContentType ?? "application/octet-stream",
            job.ResultFileName ?? $"link-job-{job.Id:N}");
    }

    public async Task<bool> ProcessNextAsync(CancellationToken cancellationToken)
    {
        var candidates = await db.LinkJobs.AsNoTracking()
            .Where(j => j.Status == "Pending" || j.Status == "Running")
            .OrderBy(j => j.CreatedUtc)
            .Take(10)
            .Select(j => j.Id)
            .ToListAsync(cancellationToken);
        foreach (var next in candidates)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var token = await LinkWorkClaim.TryClaimJobAsync(db, next, DateTime.UtcNow, DateTime.UtcNow.AddSeconds(900), cancellationToken);
            if (token is null) continue;
            await ProcessClaimedJobAsync(next, token.Value, cancellationToken);
            return true;
        }
        return false;
    }

    public async Task ProcessJobAsync(Guid jobId, CancellationToken cancellationToken)
    {
        var token = await LinkWorkClaim.TryClaimJobAsync(db, jobId, DateTime.UtcNow, DateTime.UtcNow.AddSeconds(900), cancellationToken);
        if (token is null) return;
        await ProcessClaimedJobAsync(jobId, token.Value, cancellationToken);
    }

    private async Task ProcessClaimedJobAsync(Guid jobId, Guid token, CancellationToken cancellationToken)
    {
        var owner = LinkWorkOwner.Current;
        var job = await db.LinkJobs.FirstOrDefaultAsync(j =>
            j.Id == jobId && j.ClaimToken == token && j.ClaimedBy == owner, cancellationToken);
        if (job is null) return;
        if (job.Status is "Completed" or "Failed" or "Cancelled")
        {
            job.ClaimedBy = null;
            job.ClaimToken = null;
            job.ClaimedUntilUtc = null;
            try { await db.SaveChangesAsync(cancellationToken); }
            catch (DbUpdateConcurrencyException) { db.ChangeTracker.Clear(); }
            return;
        }
        if (job.CancelRequested)
        {
            job.Status = "Cancelled";
            job.CompletedUtc = DateTime.UtcNow;
            job.Payload = null;
            job.ClaimedBy = null;
            job.ClaimToken = null;
            job.ClaimedUntilUtc = null;
            await db.SaveChangesAsync(cancellationToken);
            return;
        }

        job.Status = "Running";
        job.StartedUtc ??= DateTime.UtcNow;
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            if (job.JobType == "Import")
                await ProcessImportJobAsync(job, cancellationToken);
            else if (job.JobType == "Export")
                await ProcessExportJobAsync(job, cancellationToken);
            else
                throw new InvalidOperationException($"Unsupported job type '{job.JobType}'.");
            job.ClaimedBy = null;
            job.ClaimToken = null;
            job.ClaimedUntilUtc = null;
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Another worker reclaimed the job after lease expiry; discard stale result.
            db.ChangeTracker.Clear();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            db.ChangeTracker.Clear();
            var pending = await db.LinkJobs.FirstOrDefaultAsync(j => j.Id == jobId && j.ClaimToken == token && j.ClaimedBy == owner, CancellationToken.None);
            if (pending is not null)
            {
                pending.Status = "Pending";
                pending.ClaimedBy = null;
                pending.ClaimToken = null;
                pending.ClaimedUntilUtc = null;
                try { await db.SaveChangesAsync(CancellationToken.None); }
                catch (DbUpdateConcurrencyException) { db.ChangeTracker.Clear(); }
            }
            throw;
        }
        catch (Exception ex)
        {
            db.ChangeTracker.Clear();
            var failed = await db.LinkJobs.FirstOrDefaultAsync(j => j.Id == jobId && j.ClaimToken == token && j.ClaimedBy == owner, CancellationToken.None);
            if (failed is not null)
            {
                failed.Status = "Failed";
                failed.ErrorMessage = ex is LinkValidationException ? ex.Message : "Job processing failed.";
                failed.CompletedUtc = DateTime.UtcNow;
                failed.Payload = null;
                failed.ClaimedBy = null;
                failed.ClaimToken = null;
                failed.ClaimedUntilUtc = null;
                try { await db.SaveChangesAsync(CancellationToken.None); }
                catch (DbUpdateConcurrencyException) { db.ChangeTracker.Clear(); }
            }
        }
    }

    private async Task ProcessImportJobAsync(LinkJobRecord job, CancellationToken cancellationToken)
    {
        var parsed = await ParseImportAsync(
            JobAccess(job), job.Payload ?? [], job.FileName ?? "import.csv", cancellationToken);
        var errors = new List<LinkImportError>();
        var processed = 0;
        var succeeded = 0;
        var failed = 0;
        job.Total = parsed.Rows.Count;

        foreach (var row in parsed.Rows)
        {
            if (job.CancelRequested)
            {
                job.Status = "Cancelled";
                job.CompletedUtc = DateTime.UtcNow;
                job.ErrorReportJson = JsonSerializer.Serialize(errors, JsonOptions);
                job.Payload = null;
                await db.SaveChangesAsync(cancellationToken);
                return;
            }

            processed++;
            var rowErrors = ValidateImportRow(JobAccess(job), row, parsed.DomainsByHost);
            if (!row.Valid) rowErrors.Insert(0, row.Error ?? "Invalid row.");
            if (rowErrors.Count > 0)
            {
                failed++;
                foreach (var error in rowErrors)
                    errors.Add(new LinkImportError(row.RowNumber, "row", error));
            }
            else
            {
                try
                {
                    var access = JobAccess(job);
                    var domain = parsed.DomainsByHost[row.Host!.Trim().ToLowerInvariant()];
                    var slug = string.IsNullOrWhiteSpace(row.Slug) ? null : row.Slug.Trim().ToLowerInvariant();
                    LinkRecord? existing = null;
                    if (slug is not null)
                    {
                        existing = await tenants.ScopeLinks(db.Links, access)
                            .FirstOrDefaultAsync(l => l.DomainId == domain.Id && l.Slug == slug && l.DeletedUtc == null,
                                cancellationToken);
                    }

                    if (existing is not null && job.DuplicatePolicy == "Skip")
                    {
                        errors.Add(new LinkImportError(row.RowNumber, "slug", "Duplicate slug skipped by policy."));
                    }
                    else if (existing is not null && job.DuplicatePolicy == "Fail")
                    {
                        failed++;
                        errors.Add(new LinkImportError(row.RowNumber, "slug", "Duplicate slug already exists on this domain."));
                    }
                    else if (existing is not null)
                    {
                        var current = await links.GetAsync(access, existing.Id, cancellationToken);
                        await links.UpdateAsync(access, existing.Id, new UpdateLinkRequest(
                            Title: row.Title,
                            Description: row.Description,
                            DestinationUrl: row.DestinationUrl,
                            RedirectType: ParseRedirectType(row.RedirectType, out _),
                            ValidFromUtc: ParseDate(row.ValidFromUtc),
                            ClearValidFrom: string.IsNullOrWhiteSpace(row.ValidFromUtc),
                            ValidUntilUtc: ParseDate(row.ValidUntilUtc),
                            ClearValidUntil: string.IsNullOrWhiteSpace(row.ValidUntilUtc)), current.ETag, cancellationToken);
                        succeeded++;
                    }
                    else
                    {
                        await links.CreateAsync(access, new CreateLinkRequest(
                            row.Title!,
                            domain.Id,
                            slug,
                            row.DestinationUrl!,
                            row.Description,
                            ParseRedirectType(row.RedirectType, out _),
                            ParseDate(row.ValidFromUtc),
                            ParseDate(row.ValidUntilUtc),
                            CategoryId: null), null, cancellationToken);
                        succeeded++;
                    }
                }
                catch (LinkConflictException ex)
                {
                    failed++;
                    errors.Add(new LinkImportError(row.RowNumber, "slug", ex.Message));
                }
                catch (LinkValidationException ex)
                {
                    failed++;
                    errors.Add(new LinkImportError(row.RowNumber, "row", ex.Message));
                }
                catch (LinkPolicyException ex)
                {
                    failed++;
                    errors.Add(new LinkImportError(row.RowNumber, "row", ex.Message));
                }
                catch (LinkNotFoundException ex)
                {
                    failed++;
                    errors.Add(new LinkImportError(row.RowNumber, "row", ex.Message));
                }
            }

            var trackedJob = await db.LinkJobs.FirstOrDefaultAsync(j => j.Id == job.Id, cancellationToken)
                             ?? throw new LinkNotFoundException("Job was not found.");
            trackedJob.Total = job.Total;
            trackedJob.Processed = processed;
            trackedJob.Succeeded = succeeded;
            trackedJob.Failed = failed;
            trackedJob.ErrorReportJson = JsonSerializer.Serialize(errors, JsonOptions);
            await db.SaveChangesAsync(cancellationToken);
            job = trackedJob;
        }

        var finalJob = await db.LinkJobs.FirstAsync(j => j.Id == job.Id, cancellationToken);
        finalJob.Total = parsed.Rows.Count;
        finalJob.Processed = processed;
        finalJob.Succeeded = succeeded;
        finalJob.Failed = failed;
        finalJob.ErrorReportJson = JsonSerializer.Serialize(errors, JsonOptions);
        finalJob.Status = "Completed";
        finalJob.CompletedUtc = DateTime.UtcNow;
        finalJob.Payload = null;
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task ProcessExportJobAsync(LinkJobRecord job, CancellationToken cancellationToken)
    {
        var request = job.Payload is { Length: > 0 }
            ? JsonSerializer.Deserialize<LinkExportRequest>(job.Payload, JsonOptions) ?? new LinkExportRequest()
            : new LinkExportRequest();
        var access = JobAccess(job);
        var query = tenants.ScopeLinks(db.Links.AsNoTracking(), access);
        var status = (request.Status ?? "all").Trim().ToLowerInvariant();
        var now = DateTime.UtcNow;
        query = status switch
        {
            "active" => query.Where(l => l.DeletedUtc == null && l.IsEnabled &&
                                         (l.ValidUntilUtc == null || l.ValidUntilUtc > now) &&
                                         (l.ValidFromUtc == null || l.ValidFromUtc <= now)),
            "disabled" => query.Where(l => l.DeletedUtc == null && !l.IsEnabled),
            "expired" => query.Where(l => l.DeletedUtc == null && l.IsEnabled &&
                                          ((l.ValidUntilUtc != null && l.ValidUntilUtc <= now) ||
                                           (l.ValidFromUtc != null && l.ValidFromUtc > now))),
            "deleted" => query.Where(l => l.DeletedUtc != null),
            _ => query.Where(l => l.DeletedUtc == null),
        };
        if (request.DomainId.HasValue)
            query = query.Where(l => l.DomainId == request.DomainId.Value);
        if (request.TenantId.HasValue && !access.IsTenantScoped)
            query = query.Where(l => l.TenantId == request.TenantId.Value);
        if (request.FromUtc.HasValue)
            query = query.Where(l => l.CreatedUtc >= request.FromUtc.Value);
        if (request.ToUtc.HasValue)
            query = query.Where(l => l.CreatedUtc <= request.ToUtc.Value);

        var rows = await query
            .Include(l => l.Domain)
            .Include(l => l.Destinations)
            .Include(l => l.Category)
            .Include(l => l.TagMappings).ThenInclude(m => m.Tag)
            .OrderByDescending(l => l.CreatedUtc)
            .Take(MaxRows + 1)
            .ToListAsync(cancellationToken);
        if (rows.Count > MaxRows)
            throw new LinkValidationException([$"Export exceeds the {MaxRows} row limit; narrow the filter."]);

        var headers = new[]
        {
            "Title", "Slug", "Host", "DestinationUrl", "Description", "RedirectType", "ValidFromUtc",
            "ValidUntilUtc", "Category", "Tags", "Status", "IsEnabled", "HasPassword", "UsageLimit", "UsedCount",
            "RateLimitPerMinute", "TotalClicks", "CreatedUtc", "UpdatedUtc",
        };
        var records = rows.Select(l =>
        {
            var primary = l.Destinations.FirstOrDefault(d => d.IsPrimary) ?? l.Destinations.FirstOrDefault();
            return new[]
            {
                l.Title,
                l.Slug,
                l.Domain.Host,
                primary?.Url ?? string.Empty,
                l.Description ?? string.Empty,
                l.RedirectType.ToString(CultureInfo.InvariantCulture),
                l.ValidFromUtc?.ToString("O", CultureInfo.InvariantCulture) ?? string.Empty,
                l.ValidUntilUtc?.ToString("O", CultureInfo.InvariantCulture) ?? string.Empty,
                l.Category?.Name ?? string.Empty,
                string.Join(';', l.TagMappings.Select(m => m.Tag.Name).OrderBy(n => n, StringComparer.Ordinal)),
                l.DeletedUtc is not null ? "Deleted" : !l.IsEnabled ? "Disabled" : "Active",
                l.IsEnabled ? "true" : "false",
                (l.PasswordHash is not null).ToString().ToLowerInvariant(),
                l.UsageLimit?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
                l.UsedCount.ToString(CultureInfo.InvariantCulture),
                l.RateLimitPerMinute?.ToString(CultureInfo.InvariantCulture) ?? string.Empty,
                l.TotalClicks.ToString(CultureInfo.InvariantCulture),
                l.CreatedUtc.ToString("O", CultureInfo.InvariantCulture),
                l.UpdatedUtc.ToString("O", CultureInfo.InvariantCulture),
            };
        }).ToList();

        var format = (job.Format ?? "csv").ToLowerInvariant();
        byte[] content;
        string contentType;
        string fileName;
        if (format == "xlsx")
        {
            using var workbook = new XLWorkbook();
            var sheet = workbook.Worksheets.Add("Links");
            for (var c = 0; c < headers.Length; c++)
                sheet.Cell(1, c + 1).Value = headers[c];
            for (var r = 0; r < records.Count; r++)
            for (var c = 0; c < headers.Length; c++)
                sheet.Cell(r + 2, c + 1).Value = SanitizeSpreadsheetCell(records[r][c]);
            using var ms = new MemoryStream();
            workbook.SaveAs(ms);
            content = ms.ToArray();
            contentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
            fileName = $"tara-links-{job.Id:N}.xlsx";
        }
        else
        {
            var sb = new StringBuilder();
            sb.AppendLine(string.Join(',', headers.Select(CsvEscape)));
            foreach (var record in records)
                sb.AppendLine(string.Join(',', record.Select(v => CsvEscape(SanitizeSpreadsheetCell(v)))));
            content = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
            contentType = "text/csv; charset=utf-8";
            fileName = $"tara-links-{job.Id:N}.csv";
        }

        job.ResultContent = content;
        job.ResultFileName = fileName;
        job.ResultContentType = contentType;
        job.Total = records.Count;
        job.Processed = records.Count;
        job.Succeeded = records.Count;
        job.Status = "Completed";
        job.CompletedUtc = DateTime.UtcNow;
        job.Payload = null;
        job.ErrorReportJson = null;
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task<LinkImportParsed> ParseImportAsync(
        LinkAccessContext access,
        byte[] content,
        string fileName,
        CancellationToken cancellationToken)
    {
        if (content.Length == 0 || content.Length > MaxFileBytes)
            throw new LinkValidationException(["Import file must be between 1 byte and 2 MB."]);
        var extension = Path.GetExtension(fileName ?? string.Empty).ToLowerInvariant();
        var rawRows = extension switch
        {
            ".csv" => ParseCsvRows(DecodeText(content)),
            ".xlsx" => ParseXlsxRows(content),
            _ => throw new LinkValidationException(["Only .csv and .xlsx imports are supported."]),
        };
        if (rawRows.Count == 0)
            throw new LinkValidationException(["Import file is empty."]);
        if (rawRows.Count > MaxRows + 1)
            throw new LinkValidationException([$"Import file exceeds the {MaxRows} row limit."]);

        var headers = rawRows[0].Select(h => h.Trim().ToLowerInvariant().Replace(" ", string.Empty).Replace("_", string.Empty)).ToList();
        if (headers.Any(h => h is "password" or "passwordhash" or "hash" or "secret"))
            throw new LinkValidationException(["Password/secret columns are not allowed in import files."]);
        int ColumnIndex(params string[] names) => headers.FindIndex(h => names.Any(n => string.Equals(h, n, StringComparison.OrdinalIgnoreCase)));
        var titleIdx = ColumnIndex("title");
        var hostIdx = ColumnIndex("host", "domain", "domainhost");
        var destIdx = ColumnIndex("destinationurl", "destination", "url");
        if (titleIdx < 0 || hostIdx < 0 || destIdx < 0)
            throw new LinkValidationException(["Import file must include Title, Host and DestinationUrl columns."]);

        var slugIdx = ColumnIndex("slug");
        var descriptionIdx = ColumnIndex("description");
        var redirectIdx = ColumnIndex("redirecttype", "redirect");
        var fromIdx = ColumnIndex("validfromutc", "validfrom");
        var untilIdx = ColumnIndex("validuntilutc", "validuntil");
        var categoryIdx = ColumnIndex("category");

        var rows = new List<LinkImportRow>();
        for (var i = 1; i < rawRows.Count; i++)
        {
            var cells = rawRows[i];
            if (cells.All(string.IsNullOrWhiteSpace))
                continue;
            if (i > MaxRows)
                throw new LinkValidationException([$"Import file exceeds the {MaxRows} row limit."]);
            string? Cell(int idx) => idx >= 0 && idx < cells.Count ? cells[idx].Trim() : null;
            rows.Add(new LinkImportRow(
                i + 1,
                Cell(titleIdx),
                Cell(slugIdx),
                Cell(hostIdx)?.ToLowerInvariant(),
                Cell(destIdx),
                Cell(descriptionIdx),
                Cell(redirectIdx),
                Cell(fromIdx),
                Cell(untilIdx),
                Cell(categoryIdx)));
        }

        var domains = await tenants.ScopeDomains(db.LinkDomains.AsNoTracking(), access)
            .Where(d => d.DeletedUtc == null)
            .ToListAsync(cancellationToken);
        var domainsByHost = domains
            .GroupBy(d => d.Host.Trim().ToLowerInvariant())
            .ToDictionary(g => g.Key, g => g.First());
        return new LinkImportParsed(rows, domainsByHost);
    }

    private List<string> ValidateImportRow(LinkAccessContext access, LinkImportRow row, IReadOnlyDictionary<string, LinkDomainRecord> domainsByHost)
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(row.Title) || row.Title.Length > 256 || row.Title.Any(char.IsControl))
            errors.Add("Title must be between 1 and 256 characters.");
        if (string.IsNullOrWhiteSpace(row.Host) || !domainsByHost.TryGetValue(row.Host.Trim().ToLowerInvariant(), out var domain))
            errors.Add("Host does not match an accessible link domain.");
        else
        {
            if (access.IsTenantScoped && domain.TenantId != access.TenantId)
                errors.Add("Host is outside the tenant scope.");
            if (domain.VerificationStatus != "Verified")
                errors.Add("Domain ownership is not verified.");
            if (!domain.Enabled)
                errors.Add("Domain is disabled.");
        }

        if (!string.IsNullOrWhiteSpace(row.Slug) && !LinkSlugRules.TryValidateCustom(row.Slug, LinkSlugRules.CustomMinLength, LinkSlugRules.CustomMaxLength, null, out _, out var slugErrors))
            errors.AddRange(slugErrors);
        if (string.IsNullOrWhiteSpace(row.DestinationUrl))
        {
            errors.Add("DestinationUrl is required.");
        }
        else if (!LinkUrlRules.TryValidateDestinationUrl(row.DestinationUrl, out var destination, out var urlErrors))
        {
            errors.AddRange(urlErrors.Count > 0 ? urlErrors : ["DestinationUrl is invalid."]);
        }
        else if (destination is not null &&
                 row.Host is not null &&
                 domainsByHost.TryGetValue(row.Host.Trim().ToLowerInvariant(), out var destDomain) &&
                 !string.IsNullOrWhiteSpace(row.Slug) &&
                 LinkUrlRules.IsRedirectToSelf(destination, destDomain.Host, row.Slug))
        {
            errors.Add("Destination must not point to the short link itself.");
        }
        if (row.Description is { Length: > 2000 })
            errors.Add("Description must be at most 2000 characters.");
        if (!TryParseRedirectType(row.RedirectType, out _))
            errors.Add("RedirectType must be 301, 302, 303, 307 or 308.");
        var from = ParseDate(row.ValidFromUtc);
        var until = ParseDate(row.ValidUntilUtc);
        if (!string.IsNullOrWhiteSpace(row.ValidFromUtc) && from is null)
            errors.Add("ValidFromUtc is not a valid UTC date.");
        if (!string.IsNullOrWhiteSpace(row.ValidUntilUtc) && until is null)
            errors.Add("ValidUntilUtc is not a valid UTC date.");
        if (from.HasValue && until.HasValue && until <= from)
            errors.Add("ValidUntilUtc must be greater than ValidFromUtc.");
        if (!string.IsNullOrWhiteSpace(row.Category) && row.Category.Length > 128)
            errors.Add("Category is too long.");
        return errors;
    }

    private async Task<HashSet<(string Host, string Slug)>> LoadExistingSlugsAsync(
        LinkAccessContext access, IReadOnlyList<LinkImportRow> rows, CancellationToken cancellationToken)
    {
        var result = new HashSet<(string, string)>();
        var hosts = rows.Where(r => r.Host is not null).Select(r => r.Host!).Distinct().ToList();
        var slugs = rows.Where(r => r.Slug is not null).Select(r => r.Slug!.ToLowerInvariant()).Distinct().ToList();
        if (hosts.Count == 0 || slugs.Count == 0) return result;
        var existing = await tenants.ScopeLinks(db.Links.AsNoTracking(), access)
            .Where(l => slugs.Contains(l.Slug) && l.DeletedUtc == null)
            .Select(l => new { l.Slug, Host = l.Domain.Host })
            .ToListAsync(cancellationToken);
        foreach (var item in existing)
            result.Add((item.Host.ToLowerInvariant(), item.Slug.ToLowerInvariant()));
        return result;
    }

    private async Task<LinkJobRecord?> FindJobAsync(LinkAccessContext access, Guid jobId, CancellationToken cancellationToken, bool tracking = false)
    {
        var query = db.LinkJobs.Where(j => j.Id == jobId && j.EnvironmentId == access.EnvironmentId);
        if (access.IsTenantScoped)
            query = query.Where(j => j.TenantId == access.TenantId);
        if (!tracking) query = query.AsNoTracking();
        return await query.FirstOrDefaultAsync(cancellationToken);
    }

    private static LinkAccessContext JobAccess(LinkJobRecord job) =>
        new(
            job.EnvironmentId,
            job.CreatedBy ?? "system",
            IsAdmin: job.TenantId is null,
            IsTenantScoped: job.TenantId.HasValue,
            job.TenantId,
            LinkPermissionCatalog.All.ToHashSet(StringComparer.OrdinalIgnoreCase),
            TraceId: null);

    private static LinkJobDto MapJob(LinkJobRecord job) =>
        new(job.Id, job.JobType, job.Status, job.Total, job.Processed, job.Succeeded, job.Failed,
            job.CancelRequested, job.ErrorMessage, job.CreatedUtc, job.StartedUtc, job.CompletedUtc,
            job.ResultFileName, job.ResultContent?.Length);

    private static string NormalizeDuplicatePolicy(string? policy)
    {
        var normalized = (policy ?? "Skip").Trim();
        foreach (var candidate in new[] { "Skip", "Update", "Fail" })
        {
            if (string.Equals(candidate, normalized, StringComparison.OrdinalIgnoreCase))
                return candidate;
        }

        throw new LinkValidationException(["DuplicatePolicy must be Skip, Update or Fail."]);
    }

    private static int ParseRedirectType(string? value, out bool parsed)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            parsed = false;
            return 302;
        }

        parsed = int.TryParse(value.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var result);
        return parsed ? result : 0;
    }

    private static bool TryParseRedirectType(string? value, out int redirectType)
    {
        redirectType = ParseRedirectType(value, out var parsed);
        return (string.IsNullOrWhiteSpace(value) || parsed) && redirectType is 301 or 302 or 303 or 307 or 308;
    }

    private static DateTime? ParseDate(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        if (!DateTime.TryParse(value.Trim(), CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var parsed))
            return null;
        return DateTime.SpecifyKind(parsed, DateTimeKind.Utc);
    }

    private static string DecodeText(byte[] content)
    {
        var text = Encoding.UTF8.GetString(content);
        return text.TrimStart('\uFEFF');
    }

    private static List<List<string>> ParseCsvRows(string text)
    {
        var rows = new List<List<string>>();
        var row = new List<string>();
        var field = new StringBuilder();
        var quoted = false;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (quoted)
            {
                if (c == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"') { field.Append('"'); i++; }
                    else quoted = false;
                }
                else field.Append(c);
            }
            else if (c == '"') quoted = true;
            else if (c == ',') { row.Add(field.ToString()); field.Clear(); }
            else if (c is '\r' or '\n')
            {
                if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
                row.Add(field.ToString()); field.Clear();
                rows.Add(row); row = [];
            }
            else field.Append(c);
        }

        if (field.Length > 0 || row.Count > 0)
        {
            row.Add(field.ToString());
            rows.Add(row);
        }

        return rows;
    }

    private static List<List<string>> ParseXlsxRows(byte[] content)
    {
        try
        {
            using var stream = new MemoryStream(content);
            using var workbook = new XLWorkbook(stream);
            var sheet = workbook.Worksheets.FirstOrDefault()
                        ?? throw new LinkValidationException(["Excel file has no worksheet."]);
            var rows = new List<List<string>>();
            var lastRow = Math.Min(sheet.LastRowUsed()?.RowNumber() ?? 0, MaxRows + 1);
            var lastCol = Math.Min(sheet.LastColumnUsed()?.ColumnNumber() ?? 0, 64);
            for (var r = 1; r <= lastRow; r++)
            {
                // Reject formula cells to avoid implicit evaluation/injection paths.
                for (var c = 1; c <= lastCol; c++)
                {
                    if (sheet.Cell(r, c).HasFormula)
                        throw new LinkValidationException(["Excel formulas are not allowed in import files."]);
                }
                var cells = new List<string>(lastCol);
                for (var c = 1; c <= lastCol; c++)
                    cells.Add(sheet.Cell(r, c).GetString());
                rows.Add(cells);
            }

            return rows;
        }
        catch (LinkValidationException)
        {
            throw;
        }
        catch (Exception)
        {
            throw new LinkValidationException(["Excel file is invalid or corrupted."]);
        }
    }

    private static string CsvEscape(string value)
    {
        if (value.IndexOfAny([',', '"', '\r', '\n']) < 0) return value;
        return $"\"{value.Replace("\"", "\"\"")}\"";
    }

    public static string SanitizeSpreadsheetCell(string? value)
    {
        if (string.IsNullOrEmpty(value)) return string.Empty;
        var cleaned = new string(value.Where(c => c is not ('\r' or '\n' or '\t') && !char.IsControl(c)).ToArray());
        if (cleaned.Length > 0 && cleaned[0] is '=' or '+' or '-' or '@')
            cleaned = "'" + cleaned;
        return cleaned.Length > 2048 ? cleaned[..2048] : cleaned;
    }

    private static string SafeFileName(string? value)
    {
        var name = Path.GetFileName(value ?? "import.csv");
        var invalid = Path.GetInvalidFileNameChars();
        var cleaned = new string(name.Select(c => invalid.Contains(c) ? '_' : c).ToArray());
        return cleaned.Length > 128 ? cleaned[..128] : cleaned;
    }

    private sealed record LinkImportRow(
        int RowNumber,
        string? Title,
        string? Slug,
        string? Host,
        string? DestinationUrl,
        string? Description,
        string? RedirectType,
        string? ValidFromUtc,
        string? ValidUntilUtc,
        string? Category)
    {
        public bool Valid { get; init; } = true;
        public string? Error { get; init; }
    }

    private sealed record LinkImportParsed(
        IReadOnlyList<LinkImportRow> Rows,
        IReadOnlyDictionary<string, LinkDomainRecord> DomainsByHost);
}
