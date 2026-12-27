using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TARA.Contracts.Links;
using TARA.Persistence;
using TARA.Persistence.Links;
using TARA.UnitTests.Links;

namespace TARA.UnitTests.Links;

public sealed class LinkL2AnalyticsTests : IClassFixture<LinkApiFactory>
{
    private readonly LinkApiFactory _factory;

    public LinkL2AnalyticsTests(LinkApiFactory factory) => _factory = factory;

    [Fact]
    public async Task Advanced_analytics_rollups_dedup_late_events_retention_and_exports()
    {
        var client = _factory.CreateClient();
        var admin = await LinkL2TestHelpers.LoginAsync(client, "admin@tara.local", "Admin123!");
        var viewer = await LinkL2TestHelpers.LoginAsync(client, "viewer@tara.local", "Viewer123!");
        var envId = await LinkL2TestHelpers.CreateEnvironmentAsync(client, admin);
        var domain = await LinkL2TestHelpers.CreateVerifiedDomainAsync(client, admin, envId, $"ana2-{Guid.NewGuid():N}.example.test");
        var link = await LinkL2TestHelpers.CreateLinkAsync(client, admin, envId, domain.Id, "analytics-l2", "https://dest.example.test/ana2");

        var bucket = DateTime.UtcNow.Date.AddDays(-2).AddHours(10);
        var baseEvent = new LinkAnalyticsIngestRequest("node-l2", new[]
        {
            new LinkClickEventDto(Guid.NewGuid(), envId, link.TenantId, link.Id, domain.Id, bucket.AddMinutes(1), "Redirected", 302, 10,
                "visitor-1", "google.example", false, null, "Desktop", "Chrome", "Windows", "IR", "newsletter", "email", "spring", null, null),
            new LinkClickEventDto(Guid.NewGuid(), envId, link.TenantId, link.Id, domain.Id, bucket.AddMinutes(2), "Redirected", 302, 20,
                "visitor-2", "direct.example", false, null, "Mobile", "Safari", "iOS", "IR", null, null, null, null, null),
            new LinkClickEventDto(Guid.NewGuid(), envId, link.TenantId, link.Id, domain.Id, bucket.AddMinutes(3), "NotFound", null, 30,
                "visitor-2", "direct.example", true, null, "Mobile", "Safari", "iOS", "US", null, null, null, null, null),
        });
        using (var first = await PostIngest(client, baseEvent))
            Assert.Equal(HttpStatusCode.Accepted, first.StatusCode);
        using (var duplicate = await PostIngest(client, baseEvent))
        {
            var accepted = await duplicate.Content.ReadFromJsonAsync<LinkAnalyticsIngestAcceptedDto>();
            Assert.Equal(0, accepted!.Accepted);
        }

        // Roll up the hour/day twice: idempotent replacement, no duplicate rows.
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var rollup = scope.ServiceProvider.GetRequiredService<LinkAnalyticsRollupService>();
            Assert.Equal(3, await rollup.RollupHourAsync(envId, bucket));
            Assert.Equal(3, await rollup.RollupHourAsync(envId, bucket));
            Assert.Equal(3, await rollup.RollupDayAsync(envId, bucket));
            Assert.Equal(3, await rollup.RollupDayAsync(envId, bucket));
        }
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<TaraDbContext>();
            var hourly = await db.LinkHourlyStatistics.Where(s => s.EnvironmentId == envId).ToListAsync();
            Assert.Single(hourly);
            Assert.Equal(2, hourly[0].Clicks);
            Assert.Equal(1, hourly[0].Errors);
            Assert.Equal(2, hourly[0].UniqueVisitorsApprox);
            var daily = await db.LinkDailyStatistics.Where(s => s.EnvironmentId == envId).ToListAsync();
            Assert.Single(daily);
            Assert.Equal(2, daily[0].Clicks);
        }

        var from = bucket.AddHours(-1).ToString("O");
        var to = bucket.AddHours(2).ToString("O");
        using (var advanced = await LinkL2TestHelpers.SendAsync(client, HttpMethod.Get,
                   $"/api/v1/environments/{envId}/link-analytics/advanced?fromUtc={Uri.EscapeDataString(from)}&toUtc={Uri.EscapeDataString(to)}", admin))
        {
            var raw = await advanced.Content.ReadAsStringAsync();
            Assert.True(advanced.StatusCode == HttpStatusCode.OK, raw);
            var dto = System.Text.Json.JsonSerializer.Deserialize<LinkAdvancedAnalyticsDto>(raw, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web))!;
            Assert.Equal(2, dto.TotalClicks);
            Assert.Equal(1, dto.ErrorRequests);
            Assert.Equal(2, dto.ApproxUniqueVisitors);
            Assert.False(dto.IncludesRawEvents); // served from rollup
            Assert.Contains(dto.ByBrowser, b => b.Name == "Safari" && b.Clicks == 1);
            Assert.Contains(dto.ByDevice, b => b.Name == "Mobile" && b.Clicks == 1);
            Assert.Contains(dto.ByUtmSource, b => b.Name == "newsletter" && b.Clicks == 1);
            Assert.Contains(dto.ByCountry, b => b.Name == "IR" && b.Clicks == 2);
            Assert.Contains(dto.ByBot, b => b.Name == "true" && b.Clicks == 0);
            Assert.Contains(dto.ErrorsByCode, b => b.Name == "NotFound" && b.Clicks == 1);
            Assert.Contains(dto.ByHour, p => p.BucketStartUtc == bucket);
            Assert.Contains(dto.ByDay, p => p.BucketStartUtc == bucket.Date);
        }

        // Late event in an already-rolled hour is applied when the bucket is re-rolled.
        var late = new LinkAnalyticsIngestRequest("node-l2-late", new[]
        {
            new LinkClickEventDto(Guid.NewGuid(), envId, link.TenantId, link.Id, domain.Id, bucket.AddMinutes(50), "Redirected", 302, 5,
                "visitor-3", "late.example", false, null, "Tablet", "=1+1", "Android", "IR"),
        });
        using (var lateResponse = await PostIngest(client, late))
            Assert.Equal(HttpStatusCode.Accepted, lateResponse.StatusCode);
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var rollup = scope.ServiceProvider.GetRequiredService<LinkAnalyticsRollupService>();
            await rollup.RollupRecentAsync(800, CancellationToken.None);
            Assert.Equal(4, await rollup.RollupHourAsync(envId, bucket));
            Assert.Equal(4, await rollup.ReconcileDayAsync(envId, bucket));
        }
        using (var reconciled = await LinkL2TestHelpers.SendAsync(client, HttpMethod.Get,
                   $"/api/v1/environments/{envId}/link-analytics/advanced?fromUtc={Uri.EscapeDataString(from)}&toUtc={Uri.EscapeDataString(to)}", admin))
        {
            var dto = await reconciled.Content.ReadFromJsonAsync<LinkAdvancedAnalyticsDto>();
            Assert.Equal(3, dto!.TotalClicks);
            Assert.Equal(3, dto.ApproxUniqueVisitors);
        }

        // Export permissions + sanitized CSV/XLSX.
        using (var viewerExport = await LinkL2TestHelpers.SendAsync(client, HttpMethod.Get,
                   $"/api/v1/environments/{envId}/link-analytics/advanced/export?format=csv&fromUtc={Uri.EscapeDataString(from)}&toUtc={Uri.EscapeDataString(to)}", viewer))
            Assert.Equal(HttpStatusCode.Forbidden, viewerExport.StatusCode);
        using (var exportCsv = await LinkL2TestHelpers.SendAsync(client, HttpMethod.Get,
                   $"/api/v1/environments/{envId}/link-analytics/advanced/export?format=csv&fromUtc={Uri.EscapeDataString(from)}&toUtc={Uri.EscapeDataString(to)}", admin))
        {
            Assert.Equal(HttpStatusCode.OK, exportCsv.StatusCode);
            var csv = Encoding.UTF8.GetString(await exportCsv.Content.ReadAsByteArrayAsync());
            Assert.Contains("'=1+1", csv, StringComparison.Ordinal);
            Assert.Contains("TotalClicks", csv, StringComparison.Ordinal);
        }
        using (var exportXlsx = await LinkL2TestHelpers.SendAsync(client, HttpMethod.Get,
                   $"/api/v1/environments/{envId}/link-analytics/advanced/export?format=xlsx&fromUtc={Uri.EscapeDataString(from)}&toUtc={Uri.EscapeDataString(to)}", admin))
        {
            Assert.Equal(HttpStatusCode.OK, exportXlsx.StatusCode);
            var bytes = await exportXlsx.Content.ReadAsByteArrayAsync();
            Assert.True(bytes.Length > 4 && bytes[0] == 0x50 && bytes[1] == 0x4B);
        }

        // Retention: raw events purged after rollup; aggregates retained 24 months; old aggregates purged later.
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var rollup = scope.ServiceProvider.GetRequiredService<LinkAnalyticsRollupService>();
            var retention = await rollup.RunRetentionAsync(bucket.AddDays(120), CancellationToken.None);
            Assert.Equal(4, retention.RawEventsDeleted);
            var db = scope.ServiceProvider.GetRequiredService<TaraDbContext>();
            Assert.Equal(0, await db.LinkClickEvents.CountAsync(e => e.EnvironmentId == envId));
            Assert.True(await db.LinkHourlyStatistics.CountAsync(s => s.EnvironmentId == envId) > 0);
        }
        using (var afterRawPurge = await LinkL2TestHelpers.SendAsync(client, HttpMethod.Get,
                   $"/api/v1/environments/{envId}/link-analytics/advanced?fromUtc={Uri.EscapeDataString(from)}&toUtc={Uri.EscapeDataString(to)}", admin))
        {
            var dto = await afterRawPurge.Content.ReadFromJsonAsync<LinkAdvancedAnalyticsDto>();
            Assert.Equal(3, dto!.TotalClicks);
            Assert.False(dto.IncludesRawEvents);
        }
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var rollup = scope.ServiceProvider.GetRequiredService<LinkAnalyticsRollupService>();
            var retention = await rollup.RunRetentionAsync(bucket.AddMonths(30), CancellationToken.None);
            Assert.True(retention.HourlyStatsDeleted > 0);
            var db = scope.ServiceProvider.GetRequiredService<TaraDbContext>();
            Assert.Equal(0, await db.LinkHourlyStatistics.CountAsync(s => s.EnvironmentId == envId));
            Assert.Equal(0, await db.LinkDailyStatistics.CountAsync(s => s.EnvironmentId == envId));
        }

        // Range validation.
        using (var badRange = await LinkL2TestHelpers.SendAsync(client, HttpMethod.Get,
                   $"/api/v1/environments/{envId}/link-analytics/advanced?fromUtc={Uri.EscapeDataString(to)}&toUtc={Uri.EscapeDataString(from)}", admin))
            Assert.Equal(HttpStatusCode.BadRequest, badRange.StatusCode);
        using (var hugeRange = await LinkL2TestHelpers.SendAsync(client, HttpMethod.Get,
                   $"/api/v1/environments/{envId}/link-analytics/advanced?fromUtc=2020-01-01T00:00:00Z&toUtc=2026-01-01T00:00:00Z", admin))
            Assert.Equal(HttpStatusCode.BadRequest, hugeRange.StatusCode);
    }

    [Fact]
    public async Task Retention_settings_defaults_and_validation()
    {
        var client = _factory.CreateClient();
        var admin = await LinkL2TestHelpers.LoginAsync(client, "admin@tara.local", "Admin123!");
        var envId = await LinkL2TestHelpers.CreateEnvironmentAsync(client, admin);
        using var get = await LinkL2TestHelpers.SendAsync(client, HttpMethod.Get,
            $"/api/v1/environments/{envId}/link-settings", admin);
        var dto = await get.Content.ReadFromJsonAsync<LinkSettingsDto>();
        Assert.Equal(90, dto!.AnalyticsRawRetentionDays);
        Assert.Equal(24, dto.AnalyticsAggregateRetentionMonths);

        using (var invalid = await LinkL2TestHelpers.SendAsync(client, HttpMethod.Put,
                   $"/api/v1/environments/{envId}/link-settings", admin,
                   new { analyticsAggregateRetentionMonths = 0 }, ifMatch: dto.ETag))
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        using (var update = await LinkL2TestHelpers.SendAsync(client, HttpMethod.Put,
                   $"/api/v1/environments/{envId}/link-settings", admin,
                   new { analyticsRawRetentionDays = 60, analyticsAggregateRetentionMonths = 12 }, ifMatch: dto.ETag))
        {
            Assert.Equal(HttpStatusCode.OK, update.StatusCode);
            var updated = await update.Content.ReadFromJsonAsync<LinkSettingsDto>();
            Assert.Equal(60, updated!.AnalyticsRawRetentionDays);
            Assert.Equal(12, updated.AnalyticsAggregateRetentionMonths);
        }
    }

    private static async Task<HttpResponseMessage> PostIngest(HttpClient client, LinkAnalyticsIngestRequest payload)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/link-analytics/ingest")
        {
            Content = JsonContent.Create(payload),
        };
        request.Headers.TryAddWithoutValidation("X-Tara-Link-Ingest-Key", "test-only-link-ingest-key");
        return await client.SendAsync(request);
    }
}
