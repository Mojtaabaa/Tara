using System.Globalization;
using System.Text;
using ClosedXML.Excel;
using TARA.Contracts.Links;

namespace TARA.Persistence.Links;

/// <summary>Secure CSV/Excel export of advanced analytics with formula-injection sanitization.</summary>
public sealed class LinkAnalyticsExportService(LinkAnalyticsService analytics)
{
    public async Task<(byte[] Content, string ContentType, string FileName)> ExportAsync(
        LinkAccessContext access,
        DateTime? fromUtc,
        DateTime? toUtc,
        Guid? domainId,
        Guid? categoryId,
        Guid? tagId,
        Guid? tenantId,
        Guid? linkId,
        string format,
        CancellationToken cancellationToken)
    {
        var normalized = (format ?? "csv").Trim().ToLowerInvariant();
        if (normalized is not ("csv" or "xlsx"))
            throw new LinkValidationException(["Export format must be csv or xlsx."]);

        var report = await analytics.GetAdvancedAsync(
            access, fromUtc, toUtc, domainId, categoryId, tagId, tenantId, linkId, cancellationToken);
        var stamp = DateTime.UtcNow.ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture);
        if (normalized == "xlsx")
            return (BuildXlsx(report), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                $"tara-link-analytics-{stamp}.xlsx");
        return (BuildCsv(report), "text/csv; charset=utf-8", $"tara-link-analytics-{stamp}.csv");
    }

    private static byte[] BuildXlsx(LinkAdvancedAnalyticsDto report)
    {
        using var workbook = new XLWorkbook();
        var summary = workbook.Worksheets.Add("Summary");
        var rows = new (string Label, string Value)[]
        {
            ("EnvironmentId", report.EnvironmentId.ToString("D")),
            ("FromUtc", report.FromUtc.ToString("O", CultureInfo.InvariantCulture)),
            ("ToUtc", report.ToUtc.ToString("O", CultureInfo.InvariantCulture)),
            ("TotalClicks", report.TotalClicks.ToString(CultureInfo.InvariantCulture)),
            ("ApproxUniqueVisitors", report.ApproxUniqueVisitors.ToString(CultureInfo.InvariantCulture)),
            ("ErrorRequests", report.ErrorRequests.ToString(CultureInfo.InvariantCulture)),
            ("ErrorRatePercent", report.ErrorRatePercent.ToString(CultureInfo.InvariantCulture)),
            ("P95ResolutionMs", report.P95ResolutionMs.ToString(CultureInfo.InvariantCulture)),
            ("P99ResolutionMs", report.P99ResolutionMs.ToString(CultureInfo.InvariantCulture)),
            ("IncludesRawEvents", report.IncludesRawEvents.ToString()),
        };
        summary.Cell(1, 1).Value = "Metric";
        summary.Cell(1, 2).Value = "Value";
        for (var i = 0; i < rows.Length; i++)
        {
            summary.Cell(i + 2, 1).Value = Sanitize(rows[i].Label);
            summary.Cell(i + 2, 2).Value = Sanitize(rows[i].Value);
        }

        var points = workbook.Worksheets.Add("ByDayHour");
        points.Cell(1, 1).Value = "Granularity";
        points.Cell(1, 2).Value = "BucketStartUtc";
        points.Cell(1, 3).Value = "Clicks";
        points.Cell(1, 4).Value = "Errors";
        var row = 2;
        foreach (var p in report.ByDay)
        {
            points.Cell(row, 1).Value = "Day";
            points.Cell(row, 2).Value = p.BucketStartUtc.ToString("O", CultureInfo.InvariantCulture);
            points.Cell(row, 3).Value = p.Clicks;
            points.Cell(row, 4).Value = p.Errors;
            row++;
        }
        foreach (var p in report.ByHour)
        {
            points.Cell(row, 1).Value = "Hour";
            points.Cell(row, 2).Value = p.BucketStartUtc.ToString("O", CultureInfo.InvariantCulture);
            points.Cell(row, 3).Value = p.Clicks;
            points.Cell(row, 4).Value = p.Errors;
            row++;
        }

        var dims = workbook.Worksheets.Add("Dimensions");
        dims.Cell(1, 1).Value = "Dimension";
        dims.Cell(1, 2).Value = "Value";
        dims.Cell(1, 3).Value = "Clicks";
        row = 2;
        foreach (var (type, list) in AllBreakdowns(report))
        {
            foreach (var item in list)
            {
                dims.Cell(row, 1).Value = type;
                dims.Cell(row, 2).Value = Sanitize(item.Name);
                dims.Cell(row, 3).Value = item.Clicks;
                row++;
            }
        }

        using var ms = new MemoryStream();
        workbook.SaveAs(ms);
        return ms.ToArray();
    }

    private static byte[] BuildCsv(LinkAdvancedAnalyticsDto report)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Section,Metric,Value,Clicks");
        void Line(string section, string metric, string value, string clicks = "") =>
            sb.AppendLine(string.Join(',', new[]
            {
                section, metric, value, clicks,
            }.Select(v => CsvEscape(Sanitize(v)))));

        Line("Summary", "EnvironmentId", report.EnvironmentId.ToString("D"));
        Line("Summary", "FromUtc", report.FromUtc.ToString("O", CultureInfo.InvariantCulture));
        Line("Summary", "ToUtc", report.ToUtc.ToString("O", CultureInfo.InvariantCulture));
        Line("Summary", "TotalClicks", report.TotalClicks.ToString(CultureInfo.InvariantCulture));
        Line("Summary", "ApproxUniqueVisitors", report.ApproxUniqueVisitors.ToString(CultureInfo.InvariantCulture));
        Line("Summary", "ErrorRequests", report.ErrorRequests.ToString(CultureInfo.InvariantCulture));
        Line("Summary", "ErrorRatePercent", report.ErrorRatePercent.ToString(CultureInfo.InvariantCulture));
        Line("Summary", "P95ResolutionMs", report.P95ResolutionMs.ToString(CultureInfo.InvariantCulture));
        Line("Summary", "P99ResolutionMs", report.P99ResolutionMs.ToString(CultureInfo.InvariantCulture));
        foreach (var p in report.ByDay)
            Line("ByDay", p.BucketStartUtc.ToString("O", CultureInfo.InvariantCulture), p.Errors.ToString(CultureInfo.InvariantCulture), p.Clicks.ToString(CultureInfo.InvariantCulture));
        foreach (var p in report.ByHour)
            Line("ByHour", p.BucketStartUtc.ToString("O", CultureInfo.InvariantCulture), p.Errors.ToString(CultureInfo.InvariantCulture), p.Clicks.ToString(CultureInfo.InvariantCulture));
        foreach (var (type, list) in AllBreakdowns(report))
        {
            foreach (var item in list)
                Line(type, item.Name, string.Empty, item.Clicks.ToString(CultureInfo.InvariantCulture));
        }

        return Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
    }

    private static IEnumerable<(string Type, IReadOnlyList<LinkAnalyticsBreakdownDto> List)> AllBreakdowns(LinkAdvancedAnalyticsDto report)
    {
        yield return ("ByDomain", report.ByDomain);
        yield return ("ByTenant", report.ByTenant);
        yield return ("ByCategory", report.ByCategory);
        yield return ("ByTag", report.ByTag);
        yield return ("ByBrowser", report.ByBrowser);
        yield return ("ByOperatingSystem", report.ByOperatingSystem);
        yield return ("ByDevice", report.ByDevice);
        yield return ("ByBot", report.ByBot);
        yield return ("ByReferrer", report.ByReferrer);
        yield return ("ByUtmSource", report.ByUtmSource);
        yield return ("ByUtmMedium", report.ByUtmMedium);
        yield return ("ByUtmCampaign", report.ByUtmCampaign);
        yield return ("ByCountry", report.ByCountry);
        yield return ("ErrorsByCode", report.ErrorsByCode);
        yield return ("ByEnvironment", report.ByEnvironment);
    }

    private static string Sanitize(string? value) => LinkImportExportService.SanitizeSpreadsheetCell(value);

    private static string CsvEscape(string value)
    {
        if (value.IndexOfAny([',', '"', '\r', '\n']) < 0) return value;
        return $"\"{value.Replace("\"", "\"\"")}\"";
    }
}
