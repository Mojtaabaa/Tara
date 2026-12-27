using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using ClosedXML.Excel;
using Microsoft.Extensions.DependencyInjection;
using TARA.Contracts.Links;
using TARA.Persistence.Links;
using ZXing;
using ZXing.Common;
using ZXing.QrCode;

namespace TARA.UnitTests.Links;

public sealed class LinkL2QrAndBulkTests : IClassFixture<LinkApiFactory>
{
    private readonly LinkApiFactory _factory;

    public LinkL2QrAndBulkTests(LinkApiFactory factory) => _factory = factory;

    [Fact]
    public async Task Qr_render_png_svg_logo_templates_bulk_zip_and_permissions()
    {
        var client = _factory.CreateClient();
        var admin = await LinkL2TestHelpers.LoginAsync(client, "admin@tara.local", "Admin123!");
        var viewer = await LinkL2TestHelpers.LoginAsync(client, "viewer@tara.local", "Viewer123!");
        var envId = await LinkL2TestHelpers.CreateEnvironmentAsync(client, admin);
        var host = $"qr-{Guid.NewGuid():N}.example.test";
        var domain = await LinkL2TestHelpers.CreateVerifiedDomainAsync(client, admin, envId, host);
        var link = await LinkL2TestHelpers.CreateLinkAsync(client, admin, envId, domain.Id, "qr-link",
            "https://dest.example.test/secret-destination");
        var shortUrl = $"https://{host}/qr-link";

        using (var denied = await PostJsonAuthAsync(client, $"/api/v1/environments/{envId}/links/{link.Id}/qr", viewer, new { format = "png", size = 256 }))
            Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);

        byte[] pngBytes;
        using (var pngResponse = await PostJsonAuthAsync(client, $"/api/v1/environments/{envId}/links/{link.Id}/qr", admin,
                   new { format = "png", size = 512, foregroundColor = "#112233", backgroundColor = "#FFFFFF", errorCorrectionLevel = "M", quietZoneModules = 4 }))
        {
            Assert.Equal(HttpStatusCode.OK, pngResponse.StatusCode);
            Assert.Equal("image/png", pngResponse.Content.Headers.ContentType?.MediaType);
            pngBytes = await pngResponse.Content.ReadAsByteArrayAsync();
            Assert.Equal(shortUrl, DecodeQr(pngBytes));
        }

        // Transparent + higher size + different colors still scans.
        using (var transparent = await PostJsonAuthAsync(client, $"/api/v1/environments/{envId}/links/{link.Id}/qr", admin,
                   new { format = "png", size = 640, foregroundColor = "#000080", backgroundColor = "#FFFFFF", transparentBackground = true, errorCorrectionLevel = "Q" }))
        {
            Assert.Equal(HttpStatusCode.OK, transparent.StatusCode);
            Assert.Equal(shortUrl, DecodeQr(await transparent.Content.ReadAsByteArrayAsync()));
        }

        // Logo overlay: PNG logo data URI; SVG logo rejected; oversized/garbage rejected.
        var logoRgba = new byte[32 * 32 * 4];
        for (var i = 0; i < logoRgba.Length; i += 4)
        {
            logoRgba[i] = 220; logoRgba[i + 1] = 40; logoRgba[i + 2] = 40; logoRgba[i + 3] = 255;
        }
        var logoPng = LinkQrImageRenderer.EncodePng(32, 32, logoRgba);
        var logoBase64 = "data:image/png;base64," + Convert.ToBase64String(logoPng);
        using (var logoResponse = await PostJsonAuthAsync(client, $"/api/v1/environments/{envId}/links/{link.Id}/qr", admin,
                   new { format = "png", size = 640, errorCorrectionLevel = "H", logoBase64, logoSizePercent = 18 }))
        {
            Assert.Equal(HttpStatusCode.OK, logoResponse.StatusCode);
            Assert.Equal(shortUrl, DecodeQr(await logoResponse.Content.ReadAsByteArrayAsync()));
        }
        using (var svgLogo = await PostJsonAuthAsync(client, $"/api/v1/environments/{envId}/links/{link.Id}/qr", admin,
                   new { format = "png", size = 512, errorCorrectionLevel = "H", logoBase64 = "data:image/svg+xml;base64,PHN2Zz48L3N2Zz4=" }))
            Assert.Equal(HttpStatusCode.BadRequest, svgLogo.StatusCode);
        using (var hugeLogo = await PostJsonAuthAsync(client, $"/api/v1/environments/{envId}/links/{link.Id}/qr", admin,
                   new { format = "png", size = 512, logoBase64 = Convert.ToBase64String(new byte[300 * 1024]) }))
            Assert.Equal(HttpStatusCode.BadRequest, hugeLogo.StatusCode);
        using (var invalidOptions = await PostJsonAuthAsync(client, $"/api/v1/environments/{envId}/links/{link.Id}/qr", admin,
                   new { format = "png", size = 10, foregroundColor = "red" }))
            Assert.Equal(HttpStatusCode.BadRequest, invalidOptions.StatusCode);

        // SVG contains no destination URL (only short URL is encoded).
        using (var svgResponse = await PostJsonAuthAsync(client, $"/api/v1/environments/{envId}/links/{link.Id}/qr", admin,
                   new { format = "svg", size = 512, errorCorrectionLevel = "M" }))
        {
            var svg = await svgResponse.Content.ReadAsStringAsync();
            Assert.Equal(HttpStatusCode.OK, svgResponse.StatusCode);
            Assert.Contains("<svg", svg, StringComparison.Ordinal);
            Assert.DoesNotContain("secret-destination", svg, StringComparison.Ordinal);
        }

        // Template CRUD.
        LinkQrTemplateDto template;
        using (var createTemplate = await PostJsonAuthAsync(client, $"/api/v1/environments/{envId}/link-qr-templates", admin,
                   new { name = "Brand Template", options = new { format = "png", size = 512, foregroundColor = "#123456", errorCorrectionLevel = "H" } }))
        {
            var raw = await createTemplate.Content.ReadAsStringAsync();
            Assert.True(createTemplate.StatusCode == HttpStatusCode.Created, raw);
            template = JsonSerializer.Deserialize<LinkQrTemplateDto>(raw, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        }
        using (var list = await LinkL2TestHelpers.SendAsync(client, HttpMethod.Get,
                   $"/api/v1/environments/{envId}/link-qr-templates", admin))
        {
            var templates = await list.Content.ReadFromJsonAsync<List<LinkQrTemplateDto>>();
            Assert.Contains(templates!, t => t.Id == template.Id && t.Name == "Brand Template");
        }
        using (var update = await LinkL2TestHelpers.SendAsync(client, HttpMethod.Put,
                   $"/api/v1/environments/{envId}/link-qr-templates/{template.Id}", admin,
                   new { name = "Brand Template 2", options = new { format = "svg", size = 512 } }))
            Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        using (var delete = await LinkL2TestHelpers.SendAsync(client, HttpMethod.Delete,
                   $"/api/v1/environments/{envId}/link-qr-templates/{template.Id}", admin))
            Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);

        // Bulk QR ZIP.
        var second = await LinkL2TestHelpers.CreateLinkAsync(client, admin, envId, domain.Id, "qr-two", "https://dest.example.test/two");
        using (var bulk = await PostJsonAuthAsync(client, $"/api/v1/environments/{envId}/links/bulk/qr", admin,
                   new { linkIds = new[] { link.Id, second.Id }, options = new { format = "png", size = 384 } }))
        {
            Assert.Equal(HttpStatusCode.OK, bulk.StatusCode);
            Assert.Equal("application/zip", bulk.Content.Headers.ContentType?.MediaType);
            using var zip = new ZipArchive(new MemoryStream(await bulk.Content.ReadAsByteArrayAsync()), ZipArchiveMode.Read);
            Assert.Equal(2, zip.Entries.Count);
            Assert.All(zip.Entries, e => Assert.EndsWith(".png", e.Name));
            await using var entryStream = zip.Entries[0].Open();
            using var ms = new MemoryStream();
            await entryStream.CopyToAsync(ms);
            Assert.Equal(shortUrl, DecodeQr(ms.ToArray()));
        }
    }

    [Fact]
    public async Task Bulk_import_preview_jobs_duplicate_policies_validation_and_tenant_isolation()
    {
        var client = _factory.CreateClient();
        var admin = await LinkL2TestHelpers.LoginAsync(client, "admin@tara.local", "Admin123!");
        var envId = await LinkL2TestHelpers.CreateEnvironmentAsync(client, admin);
        var host = $"bulk-{Guid.NewGuid():N}.example.test";
        var domain = await LinkL2TestHelpers.CreateVerifiedDomainAsync(client, admin, envId, host);
        await LinkL2TestHelpers.CreateLinkAsync(client, admin, envId, domain.Id, "existing-slug", "https://dest.example.test/existing");

        var csv = string.Join("\r\n",
            "Title,Slug,Host,DestinationUrl,Description,RedirectType,ValidFromUtc,ValidUntilUtc",
            $"Bulk One,bulk-one,{host},https://dest.example.test/bulk1,,302,,",
            $"Bulk Two,,{host},https://dest.example.test/bulk2,,301,,",
            $"Bad Row,bad-row,{host},javascript:alert(1),,302,,");

        LinkImportPreviewDto preview;
        using (var response = await UploadAsync(client, admin, $"/api/v1/environments/{envId}/links/bulk/import/preview", "import.csv", Encoding.UTF8.GetBytes(csv)))
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            preview = (await response.Content.ReadFromJsonAsync<LinkImportPreviewDto>())!;
            Assert.Equal(3, preview.TotalRows);
            Assert.Equal(2, preview.ValidRows);
            Assert.Equal(1, preview.InvalidRows);
            Assert.Contains(preview.Errors, e => e.RowNumber == 4);
        }

        // Password column is rejected and never stored.
        var withPassword = "Title,Slug,Host,DestinationUrl,Password\r\nX,x," + host + ",https://dest.example.test/x,Plain!Password1";
        using (var response = await UploadAsync(client, admin, $"/api/v1/environments/{envId}/links/bulk/import/preview", "pw.csv", Encoding.UTF8.GetBytes(withPassword)))
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        // Excel formula is rejected.
        byte[] xlsxWithFormula;
        using (var wb = new XLWorkbook())
        {
            var ws = wb.Worksheets.Add("Links");
            ws.Cell(1, 1).Value = "Title";
            ws.Cell(1, 2).Value = "Host";
            ws.Cell(1, 3).Value = "DestinationUrl";
            ws.Cell(2, 1).FormulaA1 = "=1+1";
            ws.Cell(2, 2).Value = host;
            ws.Cell(2, 3).Value = "https://dest.example.test/formula";
            using var ms = new MemoryStream();
            wb.SaveAs(ms);
            xlsxWithFormula = ms.ToArray();
        }
        using (var response = await UploadAsync(client, admin, $"/api/v1/environments/{envId}/links/bulk/import/preview", "formula.xlsx", xlsxWithFormula))
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        // Create import job and process in this test (worker disabled in fixture).
        Guid jobId;
        using (var response = await UploadAsync(client, admin, $"/api/v1/environments/{envId}/links/bulk/import", "import.csv",
                   Encoding.UTF8.GetBytes(csv), "Skip"))
        {
            var raw = await response.Content.ReadAsStringAsync();
            Assert.True(response.StatusCode == HttpStatusCode.Accepted, raw);
            jobId = JsonSerializer.Deserialize<LinkJobCreatedDto>(raw, new JsonSerializerOptions(JsonSerializerDefaults.Web))!.Id;
        }
        await ProcessJobAsync(jobId);
        using (var jobGet = await LinkL2TestHelpers.SendAsync(client, HttpMethod.Get,
                   $"/api/v1/environments/{envId}/links/bulk/jobs/{jobId}", admin))
        {
            var job = (await jobGet.Content.ReadFromJsonAsync<LinkJobDto>())!;
            Assert.Equal("Completed", job.Status);
            Assert.Equal(3, job.Total);
            Assert.Equal(2, job.Succeeded);
            Assert.Equal(1, job.Failed);
        }

        // List links contains imported ones.
        using (var list = await LinkL2TestHelpers.SendAsync(client, HttpMethod.Get,
                   $"/api/v1/environments/{envId}/links?pageSize=100", admin))
        {
            var page = (await list.Content.ReadFromJsonAsync<PagedResult<LinkListItemDto>>())!;
            Assert.Contains(page.Items, l => l.ShortUrl.EndsWith("/bulk-one", StringComparison.Ordinal));
            Assert.Contains(page.Items, l => l.Title == "Bulk Two");
            Assert.Contains(page.Items, l => l.ShortUrl.EndsWith("/existing-slug", StringComparison.Ordinal));
        }

        // Duplicate policy Update updates existing slug.
        var updateCsv = $"Title,Slug,Host,DestinationUrl\r\nExisting Updated,existing-slug,{host},https://dest.example.test/existing-updated";
        using (var response = await UploadAsync(client, admin, $"/api/v1/environments/{envId}/links/bulk/import", "update.csv",
                   Encoding.UTF8.GetBytes(updateCsv), "Update"))
        {
            var raw = await response.Content.ReadAsStringAsync();
            Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
            var id = JsonSerializer.Deserialize<LinkJobCreatedDto>(raw, new JsonSerializerOptions(JsonSerializerDefaults.Web))!.Id;
            await ProcessJobAsync(id);
            using var processed = await LinkL2TestHelpers.SendAsync(client, HttpMethod.Get,
                $"/api/v1/environments/{envId}/links/bulk/jobs/{id}", admin);
            var job = await processed.Content.ReadFromJsonAsync<LinkJobDto>();
            Assert.Equal(1, job!.Succeeded);
        }
        using (var list = await LinkL2TestHelpers.SendAsync(client, HttpMethod.Get,
                   $"/api/v1/environments/{envId}/links?q=existing-slug", admin))
        {
            var page = (await list.Content.ReadFromJsonAsync<PagedResult<LinkListItemDto>>())!;
            Assert.Equal("https://dest.example.test/existing-updated", page.Items.Single().DestinationUrl);
        }

        // Bulk create/update/restore.
        using (var bulkCreate = await PostJsonAuthAsync(client, $"/api/v1/environments/{envId}/links/bulk/create", admin,
                   new { links = new[] { new { title = "Bulk API 1", domainId = domain.Id, slug = "bulk-api-1", destinationUrl = "https://dest.example.test/ba1" } } }))
        {
            Assert.Equal(HttpStatusCode.OK, bulkCreate.StatusCode);
            var result = await bulkCreate.Content.ReadFromJsonAsync<LinkBulkCreateResult>();
            Assert.Single(result!.Succeeded);
        }
        var createdId = GetCreatedLinkId(envId, admin);
        using (var bulkUpdate = await PostJsonAuthAsync(client, $"/api/v1/environments/{envId}/links/bulk/update", admin,
                   new { linkIds = new[] { createdId }, isEnabled = false }))
        {
            var result = await bulkUpdate.Content.ReadFromJsonAsync<BulkOperationResult>();
            Assert.Contains(createdId, result!.Succeeded);
        }
        using (var delete = await LinkL2TestHelpers.SendAsync(client, HttpMethod.Delete,
                   $"/api/v1/environments/{envId}/links/{createdId}", admin))
            Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        using (var bulkRestore = await PostJsonAuthAsync(client, $"/api/v1/environments/{envId}/links/bulk/restore", admin,
                   new { linkIds = new[] { createdId } }))
        {
            var result = await bulkRestore.Content.ReadFromJsonAsync<BulkOperationResult>();
            Assert.Contains(createdId, result!.Succeeded);
        }

        // Export CSV includes formula sanitization and no password/hash columns.
        var titleFormula = await LinkL2TestHelpers.CreateLinkAsync(client, admin, envId, domain.Id, "formula-title", "https://dest.example.test/formula-title",
            new { title = "=CMD|' /C calc'!A0" });
        Guid exportJobId;
        using (var export = await PostJsonAuthAsync(client, $"/api/v1/environments/{envId}/links/bulk/export", admin,
                   new { format = "csv" }))
        {
            var raw = await export.Content.ReadAsStringAsync();
            Assert.True(export.StatusCode == HttpStatusCode.Accepted, raw);
            exportJobId = JsonSerializer.Deserialize<LinkJobCreatedDto>(raw, new JsonSerializerOptions(JsonSerializerDefaults.Web))!.Id;
        }
        await ProcessJobAsync(exportJobId);
        using (var download = await LinkL2TestHelpers.SendAsync(client, HttpMethod.Get,
                   $"/api/v1/environments/{envId}/links/bulk/jobs/{exportJobId}/download", admin))
        {
            Assert.Equal(HttpStatusCode.OK, download.StatusCode);
            var csvText = Encoding.UTF8.GetString(await download.Content.ReadAsByteArrayAsync());
            Assert.Contains("'=CMD", csvText, StringComparison.Ordinal);
            Assert.Contains("HasPassword", csvText, StringComparison.Ordinal);
            Assert.DoesNotContain("PasswordHash", csvText, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(titleFormula.ShortUrl, csvText, StringComparison.Ordinal); // exported columns use slug/host
        }

        // Export XLSX.
        using (var export = await PostJsonAuthAsync(client, $"/api/v1/environments/{envId}/links/bulk/export", admin,
                   new { format = "xlsx", status = "all" }))
        {
            var job = await export.Content.ReadFromJsonAsync<LinkJobCreatedDto>();
            await ProcessJobAsync(job!.Id);
            using var download = await LinkL2TestHelpers.SendAsync(client, HttpMethod.Get,
                $"/api/v1/environments/{envId}/links/bulk/jobs/{job.Id}/download", admin);
            var bytes = await download.Content.ReadAsByteArrayAsync();
            Assert.Equal(HttpStatusCode.OK, download.StatusCode);
            Assert.True(bytes.Length > 4 && bytes[0] == 0x50 && bytes[1] == 0x4B);
        }

        // Job visibility is scoped: tenant operator cannot read an admin job.
        await LinkL2TestHelpers.CreateTenantAsync(client, admin, envId, "tenant-a");
        var operatorA = await LinkL2TestHelpers.LoginAsync(client, "tenant-a@tara.local", "TenantA123!");
        using (var cross = await LinkL2TestHelpers.SendAsync(client, HttpMethod.Get,
                   $"/api/v1/environments/{envId}/links/bulk/jobs/{jobId}", operatorA))
            Assert.Equal(HttpStatusCode.NotFound, cross.StatusCode);
        using (var crossDownload = await LinkL2TestHelpers.SendAsync(client, HttpMethod.Get,
                   $"/api/v1/environments/{envId}/links/bulk/jobs/{jobId}/download", operatorA))
            Assert.Equal(HttpStatusCode.NotFound, crossDownload.StatusCode);

        Guid GetCreatedLinkId(Guid environmentId, string token)
        {
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<TARA.Persistence.TaraDbContext>();
            return db.Links.Single(l => l.EnvironmentId == environmentId && l.Slug == "bulk-api-1").Id;
        }
    }

    private async Task ProcessJobAsync(Guid jobId)
    {
        using var scope = _factory.Services.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<LinkImportExportService>();
        await service.ProcessJobAsync(jobId, CancellationToken.None);
    }

    private static async Task<HttpResponseMessage> PostJsonAuthAsync(HttpClient client, string url, string token, object body)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = JsonContent.Create(body) };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await client.SendAsync(request);
    }

    private static async Task<HttpResponseMessage> UploadAsync(
        HttpClient client, string token, string url, string fileName, byte[] bytes, string? duplicatePolicy = null)
    {
        using var content = new MultipartFormDataContent();
        var fileContent = new ByteArrayContent(bytes);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        content.Add(fileContent, "file", fileName);
        if (duplicatePolicy is not null)
            content.Add(new StringContent(duplicatePolicy), "duplicatePolicy");
        using var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = content };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await client.SendAsync(request);
    }

    private static string DecodeQr(byte[] png)
    {
        Assert.True(LinkQrImageRenderer.TryDecodePng(png, out var image, out var error), error);
        var source = new RGBLuminanceSource(image!.Rgba, image.Width, image.Height, RGBLuminanceSource.BitmapFormat.RGBA32);
        var bitmap = new BinaryBitmap(new HybridBinarizer(source));
        var result = new QRCodeReader().decode(bitmap);
        Assert.NotNull(result);
        return result.Text;
    }
}
