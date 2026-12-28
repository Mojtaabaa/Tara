using TARA.Contracts.Security;
using System.Text.Json;
using System.Globalization;
using System.Text;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using TARA.Contracts.Links;
using TARA.Persistence.Entities;

namespace TARA.Persistence.Links;

public sealed class LinkScheduledReportService(
    TaraDbContext db,
    LinkTenantStore tenants,
    LinkEventPublisher events,
    LinkAnalyticsExportService analyticsExport,
    LinkCampaignService campaigns,
    LinkNotificationService notifications,
    Microsoft.Extensions.Configuration.IConfiguration configuration)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static string CurrentEtag(LinkScheduledReportRecord row) =>
        LinkEtag.Format(LinkEtag.Compute(row.RowVersion, row.UpdatedUtc, row.Id));

    public async Task<IReadOnlyList<LinkScheduledReportDto>> ListAsync(LinkAccessContext access, CancellationToken cancellationToken)
    {
        await tenants.EnsureEnvironmentAsync(access.EnvironmentId, cancellationToken);
        var query = db.LinkScheduledReports.AsNoTracking().Where(r => r.EnvironmentId == access.EnvironmentId);
        if (access.IsTenantScoped) query = query.Where(r => r.TenantId == access.TenantId);
        var rows = await query.OrderByDescending(r => r.CreatedUtc).ToListAsync(cancellationToken);
        return rows.Select(Map).ToList();
    }

    public async Task<LinkScheduledReportDto> GetAsync(LinkAccessContext access, Guid id, CancellationToken cancellationToken)
    {
        var row = await FindAsync(access, id, tracking: false, cancellationToken);
        return Map(row);
    }

    public async Task<LinkScheduledReportDto> CreateAsync(LinkAccessContext access, SaveLinkScheduledReportRequest request, CancellationToken cancellationToken)
    {
        await tenants.EnsureEnvironmentAsync(access.EnvironmentId, cancellationToken);
        var tenantId = access.IsTenantScoped ? access.TenantId : request.TenantId;
        if (request.TenantId.HasValue && access.IsTenantScoped && request.TenantId != access.TenantId)
            throw new LinkForbiddenException("Cross-tenant scheduled report is not allowed.");
        if (tenantId.HasValue && !await db.Tenants.AsNoTracking().AnyAsync(t => t.EnvironmentId == access.EnvironmentId && t.Id == tenantId, cancellationToken))
            throw new LinkNotFoundException("Tenant was not found.");
        var validated = Validate(access, request, tenantId);
        var now = DateTime.UtcNow;
        var first = validated.FirstRunUtc.HasValue
            ? (validated.FirstRunUtc.Value.Kind == DateTimeKind.Utc ? validated.FirstRunUtc.Value : validated.FirstRunUtc.Value.ToUniversalTime())
            : ComputeNextRun(validated.Frequency, now, "UTC");
        if (first <= now) throw new LinkValidationException(["FirstRunUtc must be in the future."]);
        var row = new LinkScheduledReportRecord
        {
            Id = Guid.NewGuid(), EnvironmentId = access.EnvironmentId, TenantId = tenantId, Name = validated.Name,
            Frequency = validated.Frequency, TimeZone = validated.TimeZone, Scope = validated.Scope, ScopeEntityId = validated.ScopeEntityId,
            Format = validated.Format, Channel = validated.Channel, RecipientRefsJson = LinkEnterpriseJson.Serialize(validated.Recipients),
            Enabled = request.Enabled, Paused = false, NextRunUtc = first, CreatedUtc = now, CreatedBy = access.Actor,
            UpdatedUtc = now, UpdatedBy = access.Actor,
        };
        db.LinkScheduledReports.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        await events.PublishAccessAsync(access, "tara.link.scheduled_report.created", tenantId, null,
            new { reportId = row.Id, name = row.Name, frequency = row.Frequency, scope = row.Scope }, cancellationToken);
        return await GetAsync(access, row.Id, cancellationToken);
    }

    public async Task<LinkScheduledReportDto> UpdateAsync(LinkAccessContext access, Guid id, SaveLinkScheduledReportRequest request, string? ifMatch, CancellationToken cancellationToken)
    {
        var row = await FindAsync(access, id, tracking: true, cancellationToken);
        LinkEtag.EnsureIfMatch(ifMatch, CurrentEtag(row));
        var validated = Validate(access, request, row.TenantId);
        row.Name = validated.Name;
        row.Frequency = validated.Frequency;
        row.TimeZone = validated.TimeZone;
        row.Scope = validated.Scope;
        row.ScopeEntityId = validated.ScopeEntityId;
        row.Format = validated.Format;
        row.Channel = validated.Channel;
        row.RecipientRefsJson = LinkEnterpriseJson.Serialize(validated.Recipients);
        row.Enabled = request.Enabled;
        if (validated.FirstRunUtc.HasValue)
        {
            var first = validated.FirstRunUtc.Value.Kind == DateTimeKind.Utc ? validated.FirstRunUtc.Value : validated.FirstRunUtc.Value.ToUniversalTime();
            if (first <= DateTime.UtcNow) throw new LinkValidationException(["FirstRunUtc must be in the future."]);
            row.NextRunUtc = first;
        }
        row.UpdatedUtc = DateTime.UtcNow;
        row.UpdatedBy = access.Actor;
        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            throw new LinkPreconditionFailedException("The scheduled report was modified by another request.");
        }
        return await GetAsync(access, id, cancellationToken);
    }

    public async Task<LinkScheduledReportDto> SetPausedAsync(LinkAccessContext access, Guid id, bool paused, string? ifMatch, CancellationToken cancellationToken)
    {
        var row = await FindAsync(access, id, tracking: true, cancellationToken);
        LinkEtag.EnsureIfMatch(ifMatch, CurrentEtag(row));
        row.Paused = paused;
        if (!paused && row.Enabled && (row.NextRunUtc is null || row.NextRunUtc <= DateTime.UtcNow))
            row.NextRunUtc = ComputeNextRun(row.Frequency, DateTime.UtcNow, row.TimeZone);
        row.UpdatedUtc = DateTime.UtcNow;
        row.UpdatedBy = access.Actor;
        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(access, id, cancellationToken);
    }

    public async Task DeleteAsync(LinkAccessContext access, Guid id, string? ifMatch, CancellationToken cancellationToken)
    {
        var row = await FindAsync(access, id, tracking: true, cancellationToken);
        LinkEtag.EnsureIfMatch(ifMatch, CurrentEtag(row));
        db.LinkScheduledReports.Remove(row);
        await db.SaveChangesAsync(cancellationToken);
        await events.PublishAccessAsync(access, "tara.link.scheduled_report.deleted", row.TenantId, null,
            new { reportId = id }, cancellationToken);
    }

    public async Task<LinkScheduledReportRunDto> RunAsync(LinkAccessContext access, Guid id, CancellationToken cancellationToken)
    {
        var row = await FindAsync(access, id, tracking: false, cancellationToken);
        return await ExecuteAsync(row, access.Actor, cancellationToken);
    }

    public async Task<IReadOnlyList<LinkScheduledReportRunDto>> ListRunsAsync(LinkAccessContext access, Guid reportId, int page, int pageSize, CancellationToken cancellationToken)
    {
        await FindAsync(access, reportId, tracking: false, cancellationToken);
        var rows = await db.LinkScheduledReportRuns.AsNoTracking()
            .Where(r => r.ReportId == reportId && r.EnvironmentId == access.EnvironmentId)
            .OrderByDescending(r => r.StartedUtc)
            .Skip((Math.Max(1, page) - 1) * Math.Clamp(pageSize, 1, 100))
            .Take(Math.Clamp(pageSize, 1, 100)).ToListAsync(cancellationToken);
        return rows.Select(MapRun).ToList();
    }

    public async Task<(byte[] Content, string ContentType, string FileName, string FileDownloadName)> GetRunContentAsync(
        LinkAccessContext access, Guid reportId, Guid runId, CancellationToken cancellationToken)
    {
        await FindAsync(access, reportId, tracking: false, cancellationToken);
        var run = await db.LinkScheduledReportRuns.AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == runId && r.ReportId == reportId && r.EnvironmentId == access.EnvironmentId, cancellationToken)
            ?? throw new LinkNotFoundException("Scheduled report run was not found.");
        return (run.Content, run.ContentType, run.FileName, run.FileName);
    }

    public async Task<int> ProcessDueReportsAsync(int batchSize, CancellationToken cancellationToken)
    {
        var leaseSeconds = Math.Clamp(configuration.GetValue("Tara:Link:ScheduledReports:WorkerLeaseSeconds", 180), 30, 1800);
        var candidates = await db.LinkScheduledReports.AsNoTracking()
            .Where(r => r.Enabled && !r.Paused && r.NextRunUtc != null && r.NextRunUtc <= DateTime.UtcNow)
            .OrderBy(r => r.NextRunUtc).Take(Math.Clamp(batchSize, 1, 20))
            .Select(r => r.Id).ToListAsync(cancellationToken);
        var processed = 0;
        foreach (var reportId in candidates)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var now = DateTime.UtcNow;
            var token = await LinkWorkClaim.TryClaimScheduledReportAsync(db, reportId, now, now.AddSeconds(leaseSeconds), cancellationToken);
            if (token is null) continue;
            var tokenValue = token.Value;
            var owner = LinkWorkOwner.Current;
            var report = await db.LinkScheduledReports.FirstOrDefaultAsync(r =>
                r.Id == reportId && r.ClaimToken == tokenValue && r.ClaimedBy == owner, cancellationToken);
            if (report is null) continue;
            using var leaseCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            var heartbeat = Task.Run(async () =>
            {
                using var timer = new PeriodicTimer(TimeSpan.FromSeconds(Math.Max(5, leaseSeconds / 3)));
                try
                {
                    while (await timer.WaitForNextTickAsync(leaseCts.Token))
                    {
                        var renewed = await LinkWorkClaim.RenewClaimIsolatedAsync(db, "links", "ScheduledReports", reportId, owner, tokenValue,
                            DateTime.UtcNow.AddSeconds(leaseSeconds), leaseCts.Token);
                        if (!renewed) { leaseCts.Cancel(); break; }
                    }
                }
                catch (OperationCanceledException) { }
            }, CancellationToken.None);
            try
            {
                await ExecuteAsync(report, "Scheduler", leaseCts.Token);
                report.NextRunUtc = report.Enabled ? ComputeNextRun(report.Frequency, DateTime.UtcNow, report.TimeZone) : null;
                report.ClaimedBy = null;
                report.ClaimToken = null;
                report.ClaimedUntilUtc = null;
                await db.SaveChangesAsync(CancellationToken.None);
                processed++;
            }
            catch (DbUpdateConcurrencyException)
            {
                db.ChangeTracker.Clear();
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                db.ChangeTracker.Clear();
                var tracked = await db.LinkScheduledReports.FirstOrDefaultAsync(r =>
                    r.Id == reportId && r.ClaimToken == tokenValue && r.ClaimedBy == owner, CancellationToken.None);
                if (tracked is not null)
                {
                    tracked.LastRunUtc = DateTime.UtcNow;
                    tracked.LastStatus = "Failed";
                    tracked.LastError = ex.Message.Length > 500 ? ex.Message[..500] : ex.Message;
                    tracked.NextRunUtc = ComputeNextRun(tracked.Frequency, DateTime.UtcNow, tracked.TimeZone);
                    tracked.ClaimedBy = null;
                    tracked.ClaimToken = null;
                    tracked.ClaimedUntilUtc = null;
                    try { await db.SaveChangesAsync(CancellationToken.None); }
                    catch (DbUpdateConcurrencyException) { db.ChangeTracker.Clear(); }
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                db.ChangeTracker.Clear();
                throw;
            }
            finally
            {
                leaseCts.Cancel();
                try { await heartbeat; } catch { /* ignore heartbeat shutdown */ }
            }
        }
        return processed;
    }

    private async Task<LinkScheduledReportRunDto> ExecuteAsync(LinkScheduledReportRecord report, string triggeredBy, CancellationToken cancellationToken)
    {
        var started = DateTime.UtcNow;
        var run = new LinkScheduledReportRunRecord
        {
            Id = Guid.NewGuid(), ReportId = report.Id, EnvironmentId = report.EnvironmentId, TenantId = report.TenantId,
            Status = "Running", TriggeredBy = triggeredBy, StartedUtc = started,
        };
        try
        {
            var to = DateTime.UtcNow;
            var from = report.Frequency switch
            {
                "Daily" => to.AddDays(-1),
                "Weekly" => to.AddDays(-7),
                "Monthly" => to.AddDays(-30),
                _ => to.AddDays(-7),
            };
            var (content, contentType, fileName, rowCount) = await BuildContentAsync(report, from, to, cancellationToken);
            run.Status = "Succeeded";
            run.Content = content;
            run.ContentType = contentType;
            run.FileName = fileName;
            run.ContentBytes = content.Length;
            run.RowCount = rowCount;
            run.CompletedUtc = DateTime.UtcNow;
            db.LinkScheduledReportRuns.Add(run);
            var tracked = await db.LinkScheduledReports.FirstOrDefaultAsync(r => r.Id == report.Id, cancellationToken);
            if (tracked is not null)
            {
                tracked.LastRunUtc = run.CompletedUtc;
                tracked.LastStatus = "Succeeded";
                tracked.LastError = null;
                tracked.UpdatedUtc = DateTime.UtcNow;
            }
            await db.SaveChangesAsync(cancellationToken);
            if (string.Equals(report.Channel, "Rasa", StringComparison.OrdinalIgnoreCase))
            {
                foreach (var recipient in LinkEnterpriseJson.ReadStringList(report.RecipientRefsJson))
                {
                    await notifications.EnqueueDirectAsync(
                        report.EnvironmentId, report.TenantId, "Email", recipient, "scheduled-report",
                        $"TARA Link scheduled report: {report.Name}",
                        $"Report {report.Name} ({report.Scope}, {report.Format}) completed. RunId={run.Id:D}; file={run.FileName}; rows={run.RowCount}.",
                        $"scheduled-report:{report.Id:N}:{run.Id:N}:{recipient}", run.Id, cancellationToken);
                }
            }
            await events.PublishAsync(report.EnvironmentId, report.TenantId, "tara.link.scheduled_report.completed", null,
                new { reportId = report.Id, runId = run.Id, status = run.Status, rows = run.RowCount }, null, report.Id.ToString("D"), cancellationToken);
            return MapRun(run);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            run.Status = "Failed";
            run.Error = ex.Message.Length > 500 ? ex.Message[..500] : ex.Message;
            run.CompletedUtc = DateTime.UtcNow;
            db.LinkScheduledReportRuns.Add(run);
            var tracked = await db.LinkScheduledReports.FirstOrDefaultAsync(r => r.Id == report.Id, cancellationToken);
            if (tracked is not null)
            {
                tracked.LastRunUtc = run.CompletedUtc;
                tracked.LastStatus = "Failed";
                tracked.LastError = run.Error;
            }
            await db.SaveChangesAsync(cancellationToken);
            return MapRun(run);
        }
    }

    private async Task<(byte[] Content, string ContentType, string FileName, int RowCount)> BuildContentAsync(
        LinkScheduledReportRecord report, DateTime fromUtc, DateTime toUtc, CancellationToken cancellationToken)
    {
        var stamp = DateTime.UtcNow.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture);
        var format = report.Format.Equals("Xlsx", StringComparison.OrdinalIgnoreCase) ? "xlsx" : "csv";
        if (!report.Scope.Equals("Campaign", StringComparison.OrdinalIgnoreCase))
        {
            var access = new LinkAccessContext(report.EnvironmentId, "system:scheduled-report", true, false, null,
                LinkPermissionCatalog.All.ToHashSet(StringComparer.OrdinalIgnoreCase), report.Id.ToString("N"));
            var exported = await analyticsExport.ExportAsync(access, fromUtc, toUtc, null, null, null,
                report.Scope.Equals("Tenant", StringComparison.OrdinalIgnoreCase) ? report.TenantId : null, null, format, cancellationToken);
            return (exported.Content, exported.ContentType, $"scheduled-report-{report.Id:N}-{stamp}.{format}", 1);
        }
        if (report.ScopeEntityId is null) throw new LinkValidationException(["Campaign scope report requires ScopeEntityId."]);
        var campaign = await db.LinkCampaigns.AsNoTracking().FirstOrDefaultAsync(c =>
            c.Id == report.ScopeEntityId.Value && c.EnvironmentId == report.EnvironmentId, cancellationToken)
            ?? throw new LinkNotFoundException("Report campaign was not found.");
        if (report.TenantId.HasValue && campaign.TenantId != report.TenantId)
            throw new LinkForbiddenException("Report campaign does not belong to the configured tenant scope.");
        var (headers, rows) = await campaigns.BuildReportRowsAsync(report.EnvironmentId, report.TenantId, campaign.Id, fromUtc, toUtc, cancellationToken);
        if (format == "xlsx")
        {
            using var workbook = new XLWorkbook();
            var ws = workbook.Worksheets.Add(SafeSheetName("CampaignReport"));
            for (var c = 0; c < headers.Count; c++) ws.Cell(1, c + 1).Value = Safe(headers[c]);
            for (var r = 0; r < rows.Count; r++)
                for (var c = 0; c < headers.Count; c++)
                    ws.Cell(r + 2, c + 1).Value = Safe(Convert.ToString(rows[r][c], CultureInfo.InvariantCulture));
            using var ms = new MemoryStream();
            workbook.SaveAs(ms);
            return (ms.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"scheduled-report-{report.Id:N}-{stamp}.xlsx", rows.Count);
        }
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(',', headers.Select(h => CsvEscape(Safe(h)))));
        foreach (var row in rows)
            sb.AppendLine(string.Join(',', row.Select(v => CsvEscape(Safe(Convert.ToString(v, CultureInfo.InvariantCulture))))));
        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
        return (bytes, "text/csv; charset=utf-8", $"scheduled-report-{report.Id:N}-{stamp}.csv", rows.Count);
    }

    private static string Safe(string? value) => LinkImportExportService.SanitizeSpreadsheetCell(value);

    private static string SafeSheetName(string name) => name.Length > 31 ? name[..31] : name;

    private static string CsvEscape(string value) =>
        value.IndexOfAny([',', '"', '\r', '\n']) < 0 ? value : $"\"{value.Replace("\"", "\"\"")}\"";

    private ValidatedReport Validate(LinkAccessContext access, SaveLinkScheduledReportRequest request, Guid? tenantId)
    {
        var errors = new List<string>();
        var name = request.Name?.Trim() ?? string.Empty;
        if (name.Length is 0 or > 128 || name.Any(char.IsControl)) errors.Add("Report name must be 1-128 characters.");
        var frequency = (request.Frequency ?? "Daily").Trim();
        if (frequency is not ("Daily" or "Weekly" or "Monthly" or "Custom")) errors.Add("Frequency must be Daily, Weekly, Monthly or Custom.");
        var tz = string.IsNullOrWhiteSpace(request.TimeZone) ? "UTC" : request.TimeZone.Trim();
        try { _ = TimeZoneInfo.FindSystemTimeZoneById(tz); }
        catch (TimeZoneNotFoundException) { errors.Add("TimeZone is invalid."); }
        catch (InvalidTimeZoneException) { errors.Add("TimeZone is invalid."); }
        var scope = (request.Scope ?? "Environment").Trim();
        if (scope is not ("Environment" or "Tenant" or "Campaign")) errors.Add("Scope must be Environment, Tenant or Campaign.");
        if (scope == "Campaign" && request.ScopeEntityId is null) errors.Add("Campaign scope requires ScopeEntityId.");
        if (scope == "Tenant" && !tenantId.HasValue) errors.Add("Tenant scope requires a tenant.");
        if (frequency == "Custom" && request.FirstRunUtc is null) errors.Add("Custom frequency requires FirstRunUtc.");
        var format = (request.Format ?? "Csv").Trim();
        if (format is not ("Csv" or "Xlsx")) errors.Add("Format must be Csv or Xlsx.");
        var channel = (request.Channel ?? "Rasa").Trim();
        if (channel is not ("Rasa" or "DownloadOnly")) errors.Add("Channel must be Rasa or DownloadOnly.");
        var recipients = (request.RecipientRefs ?? []).Select(r => r?.Trim() ?? string.Empty).Where(r => r.Length > 0).Distinct(StringComparer.Ordinal).ToList();
        if (recipients.Count is 0 or > 20) errors.Add("RecipientRefs must contain between 1 and 20 entries.");
        if (recipients.Any(r => r.Length > 128 || r.Any(char.IsWhiteSpace) || r.Any(char.IsControl))) errors.Add("RecipientRefs entries are invalid.");
        if (request.ScopeEntityId.HasValue && scope == "Campaign")
        {
            var campaign = db.LinkCampaigns.AsNoTracking().FirstOrDefault(c => c.Id == request.ScopeEntityId.Value && c.EnvironmentId == access.EnvironmentId);
            if (campaign is null) errors.Add("Campaign was not found in this environment.");
            else if (tenantId.HasValue && campaign.TenantId != tenantId) errors.Add("Campaign does not belong to the configured tenant scope.");
        }
        if (errors.Count > 0) throw new LinkValidationException(errors);
        return new ValidatedReport(name, frequency, tz, scope, request.ScopeEntityId, format, channel, recipients, request.FirstRunUtc);
    }

    private static DateTime ComputeNextRun(string frequency, DateTime fromUtc, string? timeZoneId)
    {
        TimeZoneInfo tz = TimeZoneInfo.Utc;
        if (!string.IsNullOrWhiteSpace(timeZoneId))
        {
            try { tz = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId); } catch { tz = TimeZoneInfo.Utc; }
        }
        var local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(fromUtc, DateTimeKind.Utc), tz);
        var nextLocal = frequency switch
        {
            "Daily" => local.AddDays(1),
            "Weekly" => local.AddDays(7),
            "Monthly" => local.AddMonths(1),
            _ => local.AddHours(1),
        };
        return TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(nextLocal, DateTimeKind.Unspecified), tz);
    }

    private async Task<LinkScheduledReportRecord> FindAsync(LinkAccessContext access, Guid id, bool tracking, CancellationToken cancellationToken)
    {
        await tenants.EnsureEnvironmentAsync(access.EnvironmentId, cancellationToken);
        var query = db.LinkScheduledReports.Where(r => r.Id == id && r.EnvironmentId == access.EnvironmentId);
        if (access.IsTenantScoped) query = query.Where(r => r.TenantId == access.TenantId);
        if (!tracking) query = query.AsNoTracking();
        return await query.FirstOrDefaultAsync(cancellationToken) ?? throw new LinkNotFoundException("Scheduled report was not found.");
    }

    public static LinkScheduledReportDto Map(LinkScheduledReportRecord row) =>
        new(row.Id, row.EnvironmentId, row.TenantId, row.Name, row.Frequency, row.TimeZone, row.Scope, row.ScopeEntityId,
            row.Format, row.Channel, LinkEnterpriseJson.ReadStringList(row.RecipientRefsJson), row.Enabled, row.Paused,
            row.NextRunUtc, row.LastRunUtc, row.LastStatus, row.LastError, row.CreatedBy, row.CreatedUtc, row.UpdatedUtc, CurrentEtag(row));

    public static LinkScheduledReportRunDto MapRun(LinkScheduledReportRunRecord row) =>
        new(row.Id, row.ReportId, row.EnvironmentId, row.Status, row.RowCount, row.ContentType, row.FileName,
            row.ContentBytes, row.Error, row.StartedUtc, row.CompletedUtc);

    private sealed record ValidatedReport(
        string Name, string Frequency, string TimeZone, string Scope, Guid? ScopeEntityId, string Format, string Channel,
        IReadOnlyList<string> Recipients, DateTime? FirstRunUtc);
}
