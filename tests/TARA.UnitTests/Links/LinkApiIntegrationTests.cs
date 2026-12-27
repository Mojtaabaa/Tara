using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using TARA.Common.Snapshots;
using TARA.Contracts.Links;
using TARA.Contracts.Security;
using TARA.Persistence;
using TARA.Persistence.Links;

namespace TARA.UnitTests.Links;

public sealed class LinkApiIntegrationTests : IClassFixture<LinkApiFactory>
{
    private readonly LinkApiFactory _factory;

    public LinkApiIntegrationTests(LinkApiFactory factory) => _factory = factory;

    [Fact]
    public async Task Domain_and_link_lifecycle_enforces_validation_concurrency_and_tombstone()
    {
        var client = _factory.CreateClient();
        var admin = await LoginAsync(client, "admin@tara.local", "Admin123!");
        var envId = await CreateEnvironmentAsync(client, admin);

        var host = $"go-{Guid.NewGuid():N}.example.test";
        var domain = await CreateVerifiedDomainAsync(client, admin, envId, host);

        // Viewer can read but cannot create links.
        var viewer = await LoginAsync(client, "viewer@tara.local", "Viewer123!");
        using (var viewerList = await SendAsync(client, HttpMethod.Get, $"/api/v1/environments/{envId}/links", viewer))
            Assert.Equal(HttpStatusCode.OK, viewerList.StatusCode);
        using (var viewerCreate = await SendAsync(client, HttpMethod.Post, $"/api/v1/environments/{envId}/links", viewer,
                   new { title = "nope", domainId = domain.Id, slug = "nope", destinationUrl = "https://dest.example.test/x" }))
            Assert.Equal(HttpStatusCode.Forbidden, viewerCreate.StatusCode);

        // Invalid destination URLs are rejected.
        foreach (var badUrl in new[]
                 {
                     "javascript:alert(1)",
                     "https://user:pass@example.test/",
                     "http://127.0.0.1/internal",
                     "https://example.test/a\r\nb",
                     $"https://{host}/training",
                 })
        {
            using var bad = await SendAsync(client, HttpMethod.Post, $"/api/v1/environments/{envId}/links", admin,
                new { title = "bad", domainId = domain.Id, slug = "training", destinationUrl = badUrl });
            Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        }

        LinkDto created;
        using (var create = await SendAsync(client, HttpMethod.Post, $"/api/v1/environments/{envId}/links", admin,
                   new
                   {
                       title = "Training registration",
                       domainId = domain.Id,
                       slug = "Training",
                       destinationUrl = "https://dest.example.test/register?course=42",
                       queryPolicy = new
                       {
                           mode = "AllowList",
                           allowedParams = new[] { "ref" },
                           fixedParams = new Dictionary<string, string> { ["utm_source"] = "tara" },
                       },
                   }))
        {
            Assert.Equal(HttpStatusCode.Created, create.StatusCode);
            created = (await create.Content.ReadFromJsonAsync<LinkDto>())!;
            Assert.Equal("training", created.Slug);
            Assert.Equal($"https://{host}/training", created.ShortUrl);
            Assert.Contains("\"", create.Headers.ETag?.Tag);
        }

        // Duplicate slug (case-insensitive) is rejected.
        using (var dup = await SendAsync(client, HttpMethod.Post, $"/api/v1/environments/{envId}/links", admin,
                   new { title = "dup", domainId = domain.Id, slug = "TRAINING", destinationUrl = "https://dest.example.test/other" }))
            Assert.Equal(HttpStatusCode.Conflict, dup.StatusCode);

        // Auto-generated slug is generated with configured length.
        using (var auto = await SendAsync(client, HttpMethod.Post, $"/api/v1/environments/{envId}/links", admin,
                   new { title = "Auto slug", domainId = domain.Id, destinationUrl = "https://dest.example.test/auto" }))
        {
            Assert.Equal(HttpStatusCode.Created, auto.StatusCode);
            var autoDto = (await auto.Content.ReadFromJsonAsync<LinkDto>())!;
            Assert.Equal(8, autoDto.Slug.Length);
        }

        // Update requires If-Match and valid ETag.
        using (var noMatch = await SendAsync(client, HttpMethod.Put, $"/api/v1/environments/{envId}/links/{created.Id}", admin,
                   new { destinationUrl = "https://dest.example.test/new" }))
            Assert.Equal(HttpStatusCode.PreconditionRequired, noMatch.StatusCode);

        using (var stale = await SendAsync(client, HttpMethod.Put, $"/api/v1/environments/{envId}/links/{created.Id}", admin,
                   new { destinationUrl = "https://dest.example.test/new" }, ifMatch: "\"stale\""))
            Assert.Equal(HttpStatusCode.PreconditionFailed, stale.StatusCode);

        LinkDto updated;
        using (var update = await SendAsync(client, HttpMethod.Put, $"/api/v1/environments/{envId}/links/{created.Id}", admin,
                   new { destinationUrl = "https://dest.example.test/new" }, ifMatch: created.ETag))
        {
            Assert.Equal(HttpStatusCode.OK, update.StatusCode);
            updated = (await update.Content.ReadFromJsonAsync<LinkDto>())!;
            Assert.Equal("https://dest.example.test/new", updated.DestinationUrl);
            Assert.NotEqual(created.ETag, updated.ETag);
        }

        using (var staleAfter = await SendAsync(client, HttpMethod.Put, $"/api/v1/environments/{envId}/links/{created.Id}", admin,
                   new { title = "stale" }, ifMatch: created.ETag))
            Assert.Equal(HttpStatusCode.PreconditionFailed, staleAfter.StatusCode);

        using (var duplicate = await SendAsync(client, HttpMethod.Post, $"/api/v1/environments/{envId}/links/{created.Id}/duplicate", admin,
                   new { title = "Training copy" }))
        {
            Assert.Equal(HttpStatusCode.Created, duplicate.StatusCode);
            var copy = (await duplicate.Content.ReadFromJsonAsync<LinkDto>())!;
            Assert.NotEqual(created.Id, copy.Id);
            Assert.NotEqual(created.Slug, copy.Slug);
            Assert.Equal("https://dest.example.test/new", copy.DestinationUrl);
        }

        // Disable/enable.
        using (var disable = await SendAsync(client, HttpMethod.Post, $"/api/v1/environments/{envId}/links/{created.Id}/disable", admin))
        {
            Assert.Equal(HttpStatusCode.OK, disable.StatusCode);
            Assert.Equal("Disabled", (await disable.Content.ReadFromJsonAsync<LinkDto>())!.Status);
        }

        string enabledEtag;
        using (var enable = await SendAsync(client, HttpMethod.Post, $"/api/v1/environments/{envId}/links/{created.Id}/enable", admin))
        {
            Assert.Equal(HttpStatusCode.OK, enable.StatusCode);
            var enabledDto = (await enable.Content.ReadFromJsonAsync<LinkDto>())!;
            Assert.Equal("Active", enabledDto.Status);
            enabledEtag = enabledDto.ETag!;
        }

        // Delete keeps tombstone; slug cannot be reused; restore works; purge then frees slug.
        using (var delete = await SendAsync(client, HttpMethod.Delete, $"/api/v1/environments/{envId}/links/{created.Id}", admin,
                   ifMatch: enabledEtag))
            Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);

        using (var reuse = await SendAsync(client, HttpMethod.Post, $"/api/v1/environments/{envId}/links", admin,
                   new { title = "reuse", domainId = domain.Id, slug = "training", destinationUrl = "https://dest.example.test/reuse" }))
            Assert.Equal(HttpStatusCode.Conflict, reuse.StatusCode);

        using (var restore = await SendAsync(client, HttpMethod.Post, $"/api/v1/environments/{envId}/links/{created.Id}/restore", admin))
            Assert.Equal(HttpStatusCode.OK, restore.StatusCode);

        using (var deleteAgain = await SendAsync(client, HttpMethod.Delete, $"/api/v1/environments/{envId}/links/{created.Id}", admin))
            Assert.Equal(HttpStatusCode.NoContent, deleteAgain.StatusCode);

        using (var purge = await SendAsync(client, HttpMethod.Post, $"/api/v1/environments/{envId}/links/{created.Id}/purge", admin))
            Assert.Equal(HttpStatusCode.NoContent, purge.StatusCode);

        using (var recreate = await SendAsync(client, HttpMethod.Post, $"/api/v1/environments/{envId}/links", admin,
                   new { title = "recreated", domainId = domain.Id, slug = "training", destinationUrl = "https://dest.example.test/recreated" }))
            Assert.Equal(HttpStatusCode.Created, recreate.StatusCode);

        // Domain with links cannot be deleted.
        using (var deleteDomain = await SendAsync(client, HttpMethod.Delete, $"/api/v1/environments/{envId}/link-domains/{domain.Id}", admin))
            Assert.Equal(HttpStatusCode.Conflict, deleteDomain.StatusCode);

        // Bulk operations validate per item and isolate unknown IDs.
        var secondId = (await (await SendAsync(client, HttpMethod.Post, $"/api/v1/environments/{envId}/links", admin,
            new { title = "second", domainId = domain.Id, destinationUrl = "https://dest.example.test/second" }))
            .Content.ReadFromJsonAsync<LinkDto>())!.Id;
        using (var bulk = await SendAsync(client, HttpMethod.Post, $"/api/v1/environments/{envId}/links/bulk/disable", admin,
                   new { linkIds = new[] { secondId, Guid.NewGuid() } }))
        {
            Assert.Equal(HttpStatusCode.OK, bulk.StatusCode);
            var result = (await bulk.Content.ReadFromJsonAsync<BulkOperationResult>())!;
            Assert.Single(result.Succeeded, secondId);
            Assert.Single(result.Failed);
        }
    }

    [Fact]
    public async Task Viewer_cannot_purge_and_cross_environment_link_access_is_not_found()
    {
        var client = _factory.CreateClient();
        var admin = await LoginAsync(client, "admin@tara.local", "Admin123!");
        var envA = await CreateEnvironmentAsync(client, admin);
        var envB = await CreateEnvironmentAsync(client, admin);
        var domain = await CreateVerifiedDomainAsync(client, admin, envA, $"sec-{Guid.NewGuid():N}.example.test");

        var link = (await (await SendAsync(client, HttpMethod.Post, $"/api/v1/environments/{envA}/links", admin,
                new { title = "Scoped", domainId = domain.Id, slug = "scoped", destinationUrl = "https://dest.example.test/scoped" }))
            .Content.ReadFromJsonAsync<LinkDto>())!;

        // A link from environment A is not addressable through environment B.
        using (var crossGet = await SendAsync(client, HttpMethod.Get, $"/api/v1/environments/{envB}/links/{link.Id}", admin))
            Assert.Equal(HttpStatusCode.NotFound, crossGet.StatusCode);
        using (var crossUpdate = await SendAsync(client, HttpMethod.Put, $"/api/v1/environments/{envB}/links/{link.Id}", admin,
                   new { destinationUrl = "https://dest.example.test/cross" }, ifMatch: link.ETag))
            Assert.Equal(HttpStatusCode.NotFound, crossUpdate.StatusCode);
        using (var crossDelete = await SendAsync(client, HttpMethod.Delete, $"/api/v1/environments/{envB}/links/{link.Id}", admin,
                   ifMatch: link.ETag))
            Assert.Equal(HttpStatusCode.NotFound, crossDelete.StatusCode);

        // Soft delete so the only mutating action left to test is purge.
        using (var delete = await SendAsync(client, HttpMethod.Delete, $"/api/v1/environments/{envA}/links/{link.Id}", admin,
                   ifMatch: link.ETag))
            Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);

        var viewer = await LoginAsync(client, "viewer@tara.local", "Viewer123!");
        using (var viewerPurge = await SendAsync(client, HttpMethod.Post, $"/api/v1/environments/{envA}/links/{link.Id}/purge", viewer))
            Assert.Equal(HttpStatusCode.Forbidden, viewerPurge.StatusCode);
    }

    [Fact]
    public async Task Idempotency_replays_same_response_and_rejects_payload_conflict()
    {
        var client = _factory.CreateClient();
        var admin = await LoginAsync(client, "admin@tara.local", "Admin123!");
        var envId = await CreateEnvironmentAsync(client, admin);
        var host = $"idem-{Guid.NewGuid():N}.example.test";
        var domain = await CreateVerifiedDomainAsync(client, admin, envId, host);
        var key = Guid.NewGuid().ToString("N");
        var body = new { title = "Idem", domainId = domain.Id, slug = "idem-slug", destinationUrl = "https://dest.example.test/idem" };

        using var first = await SendAsync(client, HttpMethod.Post, $"/api/v1/environments/{envId}/links", admin, body,
            headers: new Dictionary<string, string> { ["Idempotency-Key"] = key });
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        var firstDto = (await first.Content.ReadFromJsonAsync<LinkDto>())!;

        using var replay = await SendAsync(client, HttpMethod.Post, $"/api/v1/environments/{envId}/links", admin, body,
            headers: new Dictionary<string, string> { ["Idempotency-Key"] = key });
        Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
        var replayDto = (await replay.Content.ReadFromJsonAsync<LinkDto>())!;
        Assert.Equal(firstDto.Id, replayDto.Id);

        using var conflict = await SendAsync(client, HttpMethod.Post, $"/api/v1/environments/{envId}/links", admin,
            new { title = "Different", domainId = domain.Id, slug = "other-slug", destinationUrl = "https://dest.example.test/other" },
            headers: new Dictionary<string, string> { ["Idempotency-Key"] = key });
        Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
    }

    [Fact]
    public async Task Tenant_isolation_limits_tenant_operator_and_keeps_global_admin_view()
    {
        var client = _factory.CreateClient();
        var admin = await LoginAsync(client, "admin@tara.local", "Admin123!");
        var envId = await CreateEnvironmentAsync(client, admin);
        var tenantA = await CreateTenantAsync(client, admin, envId, "tenant-a");
        var tenantB = await CreateTenantAsync(client, admin, envId, "tenant-b");

        var domainA = await CreateVerifiedDomainAsync(client, admin, envId, $"a-{Guid.NewGuid():N}.example.test", tenantA);
        var domainB = await CreateVerifiedDomainAsync(client, admin, envId, $"b-{Guid.NewGuid():N}.example.test", tenantB);

        using (var createA = await SendAsync(client, HttpMethod.Post, $"/api/v1/environments/{envId}/links", admin,
                   new { title = "A", domainId = domainA.Id, slug = "link-a", destinationUrl = "https://dest.example.test/a" }))
            Assert.Equal(HttpStatusCode.Created, createA.StatusCode);
        LinkDto linkB;
        using (var createB = await SendAsync(client, HttpMethod.Post, $"/api/v1/environments/{envId}/links", admin,
                   new { title = "B", domainId = domainB.Id, slug = "link-b", destinationUrl = "https://dest.example.test/b" }))
        {
            Assert.Equal(HttpStatusCode.Created, createB.StatusCode);
            linkB = (await createB.Content.ReadFromJsonAsync<LinkDto>())!;
        }

        var operatorA = await LoginAsync(client, "tenant-a@tara.local", "TenantA123!");
        using (var list = await SendAsync(client, HttpMethod.Get, $"/api/v1/environments/{envId}/links", operatorA))
        {
            Assert.Equal(HttpStatusCode.OK, list.StatusCode);
            var page = (await list.Content.ReadFromJsonAsync<PagedResult<LinkListItemDto>>())!;
            Assert.Single(page.Items);
            Assert.Equal("link-a", page.Items[0].ShortUrl.Split('/').Last());
        }

        using (var getOther = await SendAsync(client, HttpMethod.Get, $"/api/v1/environments/{envId}/links/{linkB.Id}", operatorA))
            Assert.Equal(HttpStatusCode.NotFound, getOther.StatusCode);

        using (var createOther = await SendAsync(client, HttpMethod.Post, $"/api/v1/environments/{envId}/links", operatorA,
                   new { title = "Sneak", domainId = domainB.Id, slug = "sneak", destinationUrl = "https://dest.example.test/sneak" }))
            Assert.Equal(HttpStatusCode.NotFound, createOther.StatusCode);

        using (var domains = await SendAsync(client, HttpMethod.Get, $"/api/v1/environments/{envId}/link-domains", operatorA))
        {
            var list = (await domains.Content.ReadFromJsonAsync<List<LinkDomainDto>>())!;
            Assert.Single(list);
            Assert.Equal(domainA.Id, list[0].Id);
        }

        // Admin without tenant scope sees both.
        using (var adminList = await SendAsync(client, HttpMethod.Get, $"/api/v1/environments/{envId}/links", admin))
        {
            var page = (await adminList.Content.ReadFromJsonAsync<PagedResult<LinkListItemDto>>())!;
            Assert.Equal(2, page.Total);
        }
    }

    [Fact]
    public async Task Publish_links_snapshot_and_rollback_restore_previous_destination()
    {
        var client = _factory.CreateClient();
        var admin = await LoginAsync(client, "admin@tara.local", "Admin123!");
        var envId = await CreateEnvironmentAsync(client, admin);
        var host = $"pub-{Guid.NewGuid():N}.example.test";
        var domain = await CreateVerifiedDomainAsync(client, admin, envId, host);

        // Ensure publish has a cluster destination.
        using var createCluster = await SendAsync(client, HttpMethod.Post, $"/api/v1/environments/{envId}/clusters", admin,
            new
            {
                id = "link-test-cluster",
                policy = "RoundRobin",
                destinations = new[] { new { id = "d1", address = "http://127.0.0.1:5999/", weight = 1, enabled = true } },
            });
        Assert.True(createCluster.IsSuccessStatusCode, await createCluster.Content.ReadAsStringAsync());

        var link = (await (await SendAsync(client, HttpMethod.Post, $"/api/v1/environments/{envId}/links", admin,
                new { title = "Publish", domainId = domain.Id, slug = "pub-link", destinationUrl = "https://dest.example.test/v1" }))
            .Content.ReadFromJsonAsync<LinkDto>())!;

        var publish1 = await PublishAsync(client, admin, envId);
        Assert.Equal(HttpStatusCode.OK, publish1.StatusCode);
        var version1 = (await publish1.Content.ReadFromJsonAsync<PublishedSnapshotResponse>())!.Version;
        var linksPath = LinkLkgPaths.GetLinksFilePath();
        Assert.True(File.Exists(linksPath), $"Expected snapshot at {linksPath}");
        var snapshot1 = ReadSnapshot(linksPath);
        Assert.Equal(version1, snapshot1.Version);
        Assert.Contains("https://dest.example.test/v1", snapshot1.Resolver.Links.Single(l => l.Id == link.Id).DestinationUrl);

        using (var update = await SendAsync(client, HttpMethod.Put, $"/api/v1/environments/{envId}/links/{link.Id}", admin,
                   new { destinationUrl = "https://dest.example.test/v2" }, ifMatch: link.ETag))
            Assert.Equal(HttpStatusCode.OK, update.StatusCode);

        var publish2 = await PublishAsync(client, admin, envId);
        var version2 = (await publish2.Content.ReadFromJsonAsync<PublishedSnapshotResponse>())!.Version;
        Assert.True(version2 > version1);
        Assert.Contains("https://dest.example.test/v2", ReadSnapshot(linksPath).Resolver.Links.Single(l => l.Id == link.Id).DestinationUrl);

        using var rollback = await SendAsync(client, HttpMethod.Post, $"/api/v1/environments/{envId}/publish/rollback/{version1}", admin);
        Assert.Equal(HttpStatusCode.OK, rollback.StatusCode);
        Assert.Contains("https://dest.example.test/v1", ReadSnapshot(linksPath).Resolver.Links.Single(l => l.Id == link.Id).DestinationUrl);
    }

    [Fact]
    public async Task Analytics_ingestion_is_authenticated_idempotent_and_reported()
    {
        var client = _factory.CreateClient();
        var admin = await LoginAsync(client, "admin@tara.local", "Admin123!");
        var envId = await CreateEnvironmentAsync(client, admin);
        var domain = await CreateVerifiedDomainAsync(client, admin, envId, $"ana-{Guid.NewGuid():N}.example.test");
        var link = (await (await SendAsync(client, HttpMethod.Post, $"/api/v1/environments/{envId}/links", admin,
                new { title = "Analytics", domainId = domain.Id, slug = "ana", destinationUrl = "https://dest.example.test/ana" }))
            .Content.ReadFromJsonAsync<LinkDto>())!;

        var eventId = Guid.NewGuid();
        var payload = new LinkAnalyticsIngestRequest("test-node", new[]
        {
            new LinkClickEventDto(
                eventId, envId, link.TenantId, link.Id, domain.Id, DateTime.UtcNow, "Redirected", 302, 4,
                new string('a', 64), "referrer.example.test", false),
            new LinkClickEventDto(
                Guid.NewGuid(), envId, link.TenantId, link.Id, domain.Id, DateTime.UtcNow, "NotFound", null, 2,
                null, null, false),
        });

        using (var unauth = await client.PostAsJsonAsync("/api/v1/link-analytics/ingest", payload))
            Assert.Equal(HttpStatusCode.Unauthorized, unauth.StatusCode);

        using (var first = await PostIngestAsync(client, payload))
        {
            Assert.Equal(HttpStatusCode.Accepted, first.StatusCode);
        }

        using (var duplicate = await PostIngestAsync(client, payload))
        {
            Assert.Equal(HttpStatusCode.Accepted, duplicate.StatusCode);
            var body = await duplicate.Content.ReadFromJsonAsync<JsonElement>();
            // Duplicate eventId from first batch is ignored; NotFound event is new.
            Assert.Equal(0, body.GetProperty("accepted").GetInt32());
        }

        using (var summary = await SendAsync(client, HttpMethod.Get,
                   $"/api/v1/environments/{envId}/link-analytics/summary", admin))
        {
            Assert.Equal(HttpStatusCode.OK, summary.StatusCode);
            var dto = (await summary.Content.ReadFromJsonAsync<LinkAnalyticsSummaryDto>())!;
            Assert.Equal(1, dto.TotalLinks);
            Assert.Equal(1, dto.ClicksToday);
            Assert.Single(dto.TopLinks);
        }

        using (var linkAnalytics = await SendAsync(client, HttpMethod.Get,
                   $"/api/v1/environments/{envId}/links/{link.Id}/analytics", admin))
        {
            Assert.Equal(HttpStatusCode.OK, linkAnalytics.StatusCode);
            var dto = (await linkAnalytics.Content.ReadFromJsonAsync<LinkAnalyticsDto>())!;
            Assert.Equal(2, dto.TotalClicks);
            Assert.Equal(1, dto.RedirectSuccess);
            Assert.Equal(1, dto.RedirectFailure);
            Assert.Equal(1, dto.UniqueVisitorsApprox);
        }
    }

    [Fact]
    public async Task Capabilities_and_settings_work_with_permissions_and_etag()
    {
        var client = _factory.CreateClient();
        var admin = await LoginAsync(client, "admin@tara.local", "Admin123!");
        var envId = await CreateEnvironmentAsync(client, admin);

        using (var caps = await SendAsync(client, HttpMethod.Get, "/api/v1/link-capabilities", admin))
        {
            Assert.Equal(HttpStatusCode.OK, caps.StatusCode);
            var body = await caps.Content.ReadFromJsonAsync<JsonElement>();
            Assert.True(body.GetProperty("enabled").GetBoolean());
            var perms = body.GetProperty("permissions").EnumerateArray().Select(x => x.GetString()).ToList();
            Assert.Contains(LinkPermissions.View, perms);
            Assert.Contains(LinkPermissions.Create, perms);
        }

        using (var get = await SendAsync(client, HttpMethod.Get, $"/api/v1/environments/{envId}/link-settings", admin))
        {
            Assert.Equal(HttpStatusCode.OK, get.StatusCode);
            var dto = (await get.Content.ReadFromJsonAsync<LinkSettingsDto>())!;
            Assert.Equal(8, dto.SlugDefaultLength);
            Assert.Equal(410, dto.ExpiredStatusCode);
        }

        var viewer = await LoginAsync(client, "viewer@tara.local", "Viewer123!");
        using (var viewerPut = await SendAsync(client, HttpMethod.Put, $"/api/v1/environments/{envId}/link-settings", viewer,
                   new { slugDefaultLength = 10 }))
            Assert.Equal(HttpStatusCode.Forbidden, viewerPut.StatusCode);

        using (var bad = await SendAsync(client, HttpMethod.Put, $"/api/v1/environments/{envId}/link-settings", admin,
                   new { slugMinLength = 20, slugMaxLength = 10 }))
            Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);

        using var put = await SendAsync(client, HttpMethod.Put, $"/api/v1/environments/{envId}/link-settings", admin,
            new { slugDefaultLength = 10, rateLimitPerMinute = 1200 }, ifMatch: "*");
        Assert.Equal(HttpStatusCode.PreconditionFailed, put.StatusCode);

        using var firstGet = await SendAsync(client, HttpMethod.Get, $"/api/v1/environments/{envId}/link-settings", admin);
        var firstDto = (await firstGet.Content.ReadFromJsonAsync<LinkSettingsDto>())!;
        using var update = await SendAsync(client, HttpMethod.Put, $"/api/v1/environments/{envId}/link-settings", admin,
            new { slugDefaultLength = 10, rateLimitPerMinute = 1200 }, ifMatch: firstDto.ETag);
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        var updated = (await update.Content.ReadFromJsonAsync<LinkSettingsDto>())!;
        Assert.Equal(10, updated.SlugDefaultLength);
    }

    [Fact]
    public async Task Dns_txt_verification_marks_domain_verified_only_when_token_matches()
    {
        var fake = new FakeDnsTxtResolver();
        using var factory = _factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.AddScoped<IDnsTxtResolver>(_ => fake)));
        var client = factory.CreateClient();
        var admin = await LoginAsync(client, "admin@tara.local", "Admin123!");
        var envId = await CreateEnvironmentAsync(client, admin);
        var host = $"dns-{Guid.NewGuid():N}.example.test";

        using var create = await SendAsync(client, HttpMethod.Post, $"/api/v1/environments/{envId}/link-domains", admin,
            new { host, verificationMethod = "DnsTxt" });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var domain = (await create.Content.ReadFromJsonAsync<LinkDomainDto>())!;
        Assert.NotNull(domain.VerificationToken);
        Assert.Equal($"_tara-link.{host}", domain.VerificationRecordName);

        // Mismatched TXT value keeps domain unverified.
        fake.Value = "wrong-token";
        using (var mismatch = await SendAsync(client, HttpMethod.Post, $"/api/v1/environments/{envId}/link-domains/{domain.Id}/verify", admin,
                   new { method = "DnsTxt" }))
        {
            Assert.Equal(HttpStatusCode.OK, mismatch.StatusCode);
            var dto = (await mismatch.Content.ReadFromJsonAsync<LinkDomainDto>())!;
            Assert.NotEqual("Verified", dto.VerificationStatus);
            Assert.Equal("Mismatch", dto.DnsStatus);
        }

        // Matching TXT value verifies the domain.
        fake.Value = domain.VerificationToken!;
        using (var verified = await SendAsync(client, HttpMethod.Post, $"/api/v1/environments/{envId}/link-domains/{domain.Id}/verify", admin,
                   new { method = "DnsTxt" }))
        {
            Assert.Equal(HttpStatusCode.OK, verified.StatusCode);
            var dto = (await verified.Content.ReadFromJsonAsync<LinkDomainDto>())!;
            Assert.Equal("Verified", dto.VerificationStatus);
            Assert.Equal("Ok", dto.DnsStatus);
        }
    }

    [Fact]
    public async Task Dns_verification_failures_do_not_verify_and_verified_token_is_not_reissued()
    {
        var fake = new FakeDnsTxtResolver();
        using var factory = _factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.AddScoped<IDnsTxtResolver>(_ => fake)));
        var client = factory.CreateClient();
        var admin = await LoginAsync(client, "admin@tara.local", "Admin123!");
        var envId = await CreateEnvironmentAsync(client, admin);
        var host = $"dnsfail-{Guid.NewGuid():N}.example.test";
        using var create = await SendAsync(client, HttpMethod.Post, $"/api/v1/environments/{envId}/link-domains", admin,
            new { host, verificationMethod = "DnsTxt" });
        var domain = (await create.Content.ReadFromJsonAsync<LinkDomainDto>())!;
        var originalToken = domain.VerificationToken!;

        foreach (var status in new[] { "NotFound", "NoData", "Timeout", "TemporaryFailure", "Error" })
        {
            fake.Status = status;
            fake.Values = [];
            using var verify = await SendAsync(client, HttpMethod.Post,
                $"/api/v1/environments/{envId}/link-domains/{domain.Id}/verify", admin, new { method = "DnsTxt" });
            Assert.Equal(HttpStatusCode.OK, verify.StatusCode);
            var dto = (await verify.Content.ReadFromJsonAsync<LinkDomainDto>())!;
            Assert.Equal("PendingVerification", dto.VerificationStatus);
            Assert.Equal(status, dto.DnsStatus);
            Assert.Equal(originalToken, dto.VerificationToken);
        }

        // Multiple TXT records with token in second record (plus split TXT chunk value support covered by parser tests).
        fake.Status = "Ok";
        fake.Values = ["unrelated-value", $"prefix {originalToken} suffix"];
        using (var verified = await SendAsync(client, HttpMethod.Post,
                   $"/api/v1/environments/{envId}/link-domains/{domain.Id}/verify", admin, new { method = "DnsTxt" }))
        {
            var dto = (await verified.Content.ReadFromJsonAsync<LinkDomainDto>())!;
            Assert.Equal("Verified", dto.VerificationStatus);
            Assert.Equal("Ok", dto.DnsStatus);
        }

        // Replaying an invalid value after verification must not unverify or issue a new token/challenge.
        fake.Values = ["wrong-value"];
        using (var recheck = await SendAsync(client, HttpMethod.Post,
                   $"/api/v1/environments/{envId}/link-domains/{domain.Id}/verify", admin, new { method = "DnsTxt" }))
        {
            var dto = (await recheck.Content.ReadFromJsonAsync<LinkDomainDto>())!;
            Assert.Equal("Verified", dto.VerificationStatus);
            Assert.Equal("Mismatch", dto.DnsStatus);
        }

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<TaraDbContext>();
            Assert.Equal(1, await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.CountAsync(
                db.LinkDomainVerifications.Where(v => v.DomainId == domain.Id)));
        }

        // Expired challenge is replaced and old pending record is marked Expired.
        var host2 = $"dnsexp-{Guid.NewGuid():N}.example.test";
        using var create2 = await SendAsync(client, HttpMethod.Post, $"/api/v1/environments/{envId}/link-domains", admin,
            new { host = host2, verificationMethod = "DnsTxt" });
        var domain2 = (await create2.Content.ReadFromJsonAsync<LinkDomainDto>())!;
        var oldToken2 = domain2.VerificationToken!;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<TaraDbContext>();
            var pending = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.FirstAsync(
                db.LinkDomainVerifications.Where(v => v.DomainId == domain2.Id && v.Status == "Pending"));
            pending.ExpiresUtc = DateTime.UtcNow.AddMinutes(-5);
            await db.SaveChangesAsync();
        }

        fake.Status = "Ok";
        fake.Values = [oldToken2];
        using (var expired = await SendAsync(client, HttpMethod.Post,
                   $"/api/v1/environments/{envId}/link-domains/{domain2.Id}/verify", admin, new { method = "DnsTxt" }))
        {
            var dto = (await expired.Content.ReadFromJsonAsync<LinkDomainDto>())!;
            Assert.Equal("PendingVerification", dto.VerificationStatus);
            Assert.NotEqual(oldToken2, dto.VerificationToken);
        }

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<TaraDbContext>();
            Assert.Equal(1, await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.CountAsync(
                db.LinkDomainVerifications.Where(v => v.DomainId == domain2.Id && v.Status == "Expired")));
        }
    }

    private sealed class FakeDnsTxtResolver : IDnsTxtResolver
    {
        public string? Value { get; set; }
        public string? Status { get; set; }
        public IReadOnlyList<string>? Values { get; set; }

        public Task<DnsTxtLookupResult> ResolveTxtAsync(string recordName, CancellationToken cancellationToken)
        {
            var values = Values ?? (Value is null ? [] : [Value]);
            var status = Status ?? (Value is null ? "Error" : "Ok");
            return Task.FromResult(new DnsTxtLookupResult(values, status));
        }
    }

    private async Task<HttpResponseMessage> PostIngestAsync(HttpClient client, object payload)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/link-analytics/ingest")
        {
            Content = JsonContent.Create(payload),
        };
        request.Headers.TryAddWithoutValidation("X-Tara-Link-Ingest-Key", "test-only-link-ingest-key");
        return await client.SendAsync(request);
    }

    private async Task<HttpResponseMessage> PublishAsync(HttpClient client, string token, Guid envId)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/environments/{envId}/publish/snapshot");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await client.SendAsync(request);
    }

    private static LinkSnapshotEnvelope ReadSnapshot(string path)
    {
        var json = File.ReadAllText(path);
        Assert.True(LinkSnapshotSerializer.TryDeserializeAndVerify(json, out var envelope, out var reason), reason);
        return envelope!;
    }

    private async Task<HttpResponseMessage> SendAsync(
        HttpClient client,
        HttpMethod method,
        string url,
        string token,
        object? body = null,
        string? ifMatch = null,
        Dictionary<string, string>? headers = null)
    {
        using var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (!string.IsNullOrWhiteSpace(ifMatch))
            request.Headers.TryAddWithoutValidation("If-Match", ifMatch);
        if (headers is not null)
        {
            foreach (var pair in headers)
                request.Headers.TryAddWithoutValidation(pair.Key, pair.Value);
        }

        if (body is not null)
            request.Content = JsonContent.Create(body);
        return await client.SendAsync(request);
    }

    private async Task<string> LoginAsync(HttpClient client, string username, string password)
    {
        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { username, password });
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return body.GetProperty("accessToken").GetString()!;
    }

    private async Task<Guid> CreateEnvironmentAsync(HttpClient client, string token)
    {
        using var response = await SendAsync(client, HttpMethod.Post, "/api/v1/environments", token,
            new { name = $"link-env-{Guid.NewGuid():N}"[..28], isProduction = false });
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return body.GetProperty("id").GetGuid();
    }

    private async Task<Guid> CreateTenantAsync(HttpClient client, string token, Guid envId, string externalKey)
    {
        using var response = await SendAsync(client, HttpMethod.Post,
            $"/api/v1/environments/{envId}/gateway/tenants", token, new { externalKey });
        var raw = await response.Content.ReadAsStringAsync();
        if (!response.IsSuccessStatusCode)
        {
            var detail = raw;
            try
            {
                using var errDoc = JsonDocument.Parse(raw);
                if (errDoc.RootElement.TryGetProperty("publicUrl", out var urlEl))
                {
                    using var detailResponse = await client.GetAsync(urlEl.GetString());
                    detail += " DETAIL=" + await detailResponse.Content.ReadAsStringAsync();
                }
            }
            catch
            {
                // ignore diagnostic parse errors
            }

            Assert.Fail($"{response.StatusCode}: {detail}");
        }
        using var doc = JsonDocument.Parse(raw);
        return doc.RootElement.GetProperty("id").GetGuid();
    }

    private async Task<LinkDomainDto> CreateVerifiedDomainAsync(
        HttpClient client,
        string token,
        Guid envId,
        string host,
        Guid? tenantId = null)
    {
        using var create = await SendAsync(client, HttpMethod.Post,
            $"/api/v1/environments/{envId}/link-domains", token,
            new { host, tenantId, verificationMethod = "DnsTxt" });
        var createBody = await create.Content.ReadAsStringAsync();
        Assert.True(create.StatusCode == HttpStatusCode.Created, createBody);
        var domain = (await create.Content.ReadFromJsonAsync<LinkDomainDto>())!;
        Assert.Equal("PendingVerification", domain.VerificationStatus);

        using var verify = await SendAsync(client, HttpMethod.Post,
            $"/api/v1/environments/{envId}/link-domains/{domain.Id}/verify", token,
            new { method = "AdminApproval", evidence = "internal domain approved by test" });
        var verifyBody = await verify.Content.ReadAsStringAsync();
        Assert.True(verify.StatusCode == HttpStatusCode.OK, verifyBody);
        return (await verify.Content.ReadFromJsonAsync<LinkDomainDto>())!;
    }

    private sealed record PublishedSnapshotResponse(int Version, string Sha256, string LkgDirectory);
}
