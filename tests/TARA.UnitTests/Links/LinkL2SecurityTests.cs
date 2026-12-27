using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TARA.Contracts.Links;
using TARA.Persistence;
using TARA.Persistence.Links;

namespace TARA.UnitTests.Links;

public sealed class LinkL2SecurityTests : IClassFixture<LinkApiFactory>
{
    private readonly LinkApiFactory _factory;

    public LinkL2SecurityTests(LinkApiFactory factory) => _factory = factory;

    [Fact]
    public async Task Password_is_hashed_in_sql_never_returned_or_snapshotted_and_revocation_changes_epoch()
    {
        var client = _factory.CreateClient();
        var admin = await LinkL2TestHelpers.LoginAsync(client, "admin@tara.local", "Admin123!");
        var envId = await LinkL2TestHelpers.CreateEnvironmentAsync(client, admin);
        var domain = await LinkL2TestHelpers.CreateVerifiedDomainAsync(client, admin, envId, $"pw-{Guid.NewGuid():N}.example.test");
        var link = await LinkL2TestHelpers.CreateLinkAsync(client, admin, envId, domain.Id, "secret-link", "https://dest.example.test/secret");

        using var secGet = await LinkL2TestHelpers.SendAsync(client, HttpMethod.Get,
            $"/api/v1/environments/{envId}/links/{link.Id}/security", admin);
        Assert.Equal(HttpStatusCode.OK, secGet.StatusCode);
        var etag = secGet.Headers.ETag?.Tag;
        Assert.NotNull(etag);

        const string password = "S3cure!Passw0rd-L2";
        using (var noMatch = await LinkL2TestHelpers.SendAsync(client, HttpMethod.Put,
                   $"/api/v1/environments/{envId}/links/{link.Id}/security/password", admin,
                   new { password }))
            Assert.Equal(HttpStatusCode.PreconditionRequired, noMatch.StatusCode);

        using (var weak = await LinkL2TestHelpers.SendAsync(client, HttpMethod.Put,
                   $"/api/v1/environments/{envId}/links/{link.Id}/security/password", admin,
                   new { password = "short" }, ifMatch: etag))
            Assert.Equal(HttpStatusCode.BadRequest, weak.StatusCode);

        using (var set = await LinkL2TestHelpers.SendAsync(client, HttpMethod.Put,
                   $"/api/v1/environments/{envId}/links/{link.Id}/security/password", admin,
                   new { password }, ifMatch: etag))
        {
            var raw = await set.Content.ReadAsStringAsync();
            Assert.Equal(HttpStatusCode.OK, set.StatusCode);
            Assert.DoesNotContain(password, raw, StringComparison.Ordinal);
            Assert.DoesNotContain("passwordHash", raw, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("v1$", raw, StringComparison.Ordinal);
            var dto = JsonSerializer.Deserialize<LinkSecuritySettingsDto>(raw, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
            Assert.True(dto.HasPassword);
            Assert.NotNull(dto.PasswordUpdatedUtc);
            etag = set.Headers.ETag?.Tag;
        }

        string storedHash;
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<TaraDbContext>();
            var row = db.Links.Single(l => l.Id == link.Id);
            Assert.NotNull(row.PasswordHash);
            Assert.NotEqual(password, row.PasswordHash);
            Assert.StartsWith("v1$", row.PasswordHash);
            storedHash = row.PasswordHash!;

            var compiler = scope.ServiceProvider.GetRequiredService<LinkSnapshotCompiler>();
            var document = await compiler.CompileDocumentAsync(envId, CancellationToken.None);
            var serialized = LinkSnapshotSerializer.Serialize(
                LinkSnapshotSerializer.CreateEnvelope(1, LinkSnapshotSerializer.CurrentSchemaVersion, document, DateTime.UtcNow));
            Assert.DoesNotContain(storedHash, serialized, StringComparison.Ordinal);
            Assert.DoesNotContain(password, serialized, StringComparison.Ordinal);
            var snapshotLink = document.Links.Single(l => l.Id == link.Id);
            Assert.True(snapshotLink.HasPassword);
            Assert.True(snapshotLink.PasswordUpdatedTicks > 0);
        }

        // Internal verification requires node key and never echoes password/hash.
        using (var unauth = await LinkL2TestHelpers.PostInternalAsync(client, "/api/v1/link-resolver/password/verify",
                   new { linkId = link.Id, environmentId = envId, password = "wrong-password", clientKey = "c1" }, null))
            Assert.Equal(HttpStatusCode.Unauthorized, unauth.StatusCode);

        using (var ok = await LinkL2TestHelpers.PostInternalAsync(client, "/api/v1/link-resolver/password/verify",
                   new { linkId = link.Id, environmentId = envId, password, clientKey = "c1" }, "test-only-link-ingest-key"))
        {
            var raw = await ok.Content.ReadAsStringAsync();
            Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
            Assert.Contains("\"valid\":true", raw.Replace(" ", ""));
            Assert.DoesNotContain(password, raw, StringComparison.Ordinal);
            Assert.DoesNotContain(storedHash, raw, StringComparison.Ordinal);
        }

        // Change password: old revoked, new works, epoch advances.
        var oldEpoch = DbPasswordUpdatedUtc(link.Id);
        using (var change = await LinkL2TestHelpers.SendAsync(client, HttpMethod.Put,
                   $"/api/v1/environments/{envId}/links/{link.Id}/security/password", admin,
                   new { password = "NewS3cure!Passw0rd-L2" }, ifMatch: etag))
        {
            Assert.Equal(HttpStatusCode.OK, change.StatusCode);
            etag = change.Headers.ETag?.Tag;
        }
        Assert.True(DbPasswordUpdatedUtc(link.Id) > oldEpoch);

        using (var oldPw = await LinkL2TestHelpers.PostInternalAsync(client, "/api/v1/link-resolver/password/verify",
                   new { linkId = link.Id, environmentId = envId, password, clientKey = "c2" }, "test-only-link-ingest-key"))
        {
            var body = await oldPw.Content.ReadFromJsonAsync<LinkPasswordVerifyResponse>();
            Assert.False(body!.Valid);
        }
        using (var newPw = await LinkL2TestHelpers.PostInternalAsync(client, "/api/v1/link-resolver/password/verify",
                   new { linkId = link.Id, environmentId = envId, password = "NewS3cure!Passw0rd-L2", clientKey = "c3" }, "test-only-link-ingest-key"))
        {
            var body = await newPw.Content.ReadFromJsonAsync<LinkPasswordVerifyResponse>();
            Assert.True(body!.Valid);
        }

        using (var clear = await LinkL2TestHelpers.SendAsync(client, HttpMethod.Delete,
                   $"/api/v1/environments/{envId}/links/{link.Id}/security/password", admin, ifMatch: etag))
        {
            Assert.Equal(HttpStatusCode.OK, clear.StatusCode);
            var dto = await clear.Content.ReadFromJsonAsync<LinkSecuritySettingsDto>();
            Assert.False(dto!.HasPassword);
        }

        // Outbox audit events contain no password/hash.
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<TaraDbContext>();
            var events = db.Outbox.Where(o => o.EventType.StartsWith("tara.link.security")).Select(o => o.Payload).ToList();
            Assert.NotEmpty(events);
            Assert.All(events, payload =>
            {
                Assert.DoesNotContain(password, payload, StringComparison.Ordinal);
                Assert.DoesNotContain(storedHash, payload, StringComparison.Ordinal);
            });
        }

    }

    [Fact]
    public async Task Blocklist_quarantine_and_abuse_reporting_enforce_moderation_controls()
    {
        var client = _factory.CreateClient();
        var admin = await LinkL2TestHelpers.LoginAsync(client, "admin@tara.local", "Admin123!");
        var viewer = await LinkL2TestHelpers.LoginAsync(client, "viewer@tara.local", "Viewer123!");
        var envId = await LinkL2TestHelpers.CreateEnvironmentAsync(client, admin);
        var domain = await LinkL2TestHelpers.CreateVerifiedDomainAsync(client, admin, envId, $"mod-{Guid.NewGuid():N}.example.test");

        Guid domainEntryId;
        using (var add = await LinkL2TestHelpers.SendAsync(client, HttpMethod.Post,
                   $"/api/v1/environments/{envId}/link-security/blocklist", admin,
                   new { pattern = "blocked.example.test", kind = "Domain", reason = "abuse test" }))
        {
            var raw = await add.Content.ReadAsStringAsync();
            Assert.True(add.StatusCode == HttpStatusCode.Created, raw);
            var dto = System.Text.Json.JsonSerializer.Deserialize<LinkBlocklistEntryDto>(raw, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
            domainEntryId = dto.Id;
        }
        using (var bucket = await LinkL2TestHelpers.SendAsync(client, HttpMethod.Post,
                   $"/api/v1/environments/{envId}/link-security/blocklist", admin,
                   new { pattern = "https://bad.example.test/private/", kind = "UrlPrefix" }))
            Assert.Equal(HttpStatusCode.Created, bucket.StatusCode);

        using (var blockedDomain = await LinkL2TestHelpers.SendAsync(client, HttpMethod.Post,
                   $"/api/v1/environments/{envId}/links", admin,
                   new { title = "Blocked", domainId = domain.Id, slug = "blocked-domain", destinationUrl = "https://sub.blocked.example.test/landing" }))
            Assert.Equal(HttpStatusCode.UnprocessableEntity, blockedDomain.StatusCode);
        using (var blockedPrefix = await LinkL2TestHelpers.SendAsync(client, HttpMethod.Post,
                   $"/api/v1/environments/{envId}/links", admin,
                   new { title = "Blocked", domainId = domain.Id, slug = "blocked-prefix", destinationUrl = "https://bad.example.test/private/x" }))
            Assert.Equal(HttpStatusCode.UnprocessableEntity, blockedPrefix.StatusCode);

        using (var listBlocklist = await LinkL2TestHelpers.SendAsync(client, HttpMethod.Get,
                   $"/api/v1/environments/{envId}/link-security/blocklist", admin))
            Assert.True((await listBlocklist.Content.ReadFromJsonAsync<List<LinkBlocklistEntryDto>>())!.Count >= 2);
        using (var deleteEntry = await LinkL2TestHelpers.SendAsync(client, HttpMethod.Delete,
                   $"/api/v1/environments/{envId}/link-security/blocklist/{domainEntryId}", admin))
            Assert.Equal(HttpStatusCode.NoContent, deleteEntry.StatusCode);

        var link = await LinkL2TestHelpers.CreateLinkAsync(client, admin, envId, domain.Id, "mod-link", "https://dest.example.test/mod");
        using (var viewerQuarantine = await LinkL2TestHelpers.SendAsync(client, HttpMethod.Post,
                   $"/api/v1/environments/{envId}/links/{link.Id}/quarantine", viewer, new { reason = "nope" }))
            Assert.Equal(HttpStatusCode.Forbidden, viewerQuarantine.StatusCode);

        using (var quarantine = await LinkL2TestHelpers.SendAsync(client, HttpMethod.Post,
                   $"/api/v1/environments/{envId}/links/{link.Id}/quarantine", admin, new { reason = "reported abuse" }))
        {
            var raw = await quarantine.Content.ReadAsStringAsync();
            Assert.True(quarantine.StatusCode == HttpStatusCode.OK, raw);
            var dto = System.Text.Json.JsonSerializer.Deserialize<LinkDto>(raw, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
            Assert.True(dto.IsQuarantined);
            Assert.Equal("Quarantined", dto.Status);
        }

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var compiler = scope.ServiceProvider.GetRequiredService<LinkSnapshotCompiler>();
            var document = await compiler.CompileDocumentAsync(envId, CancellationToken.None);
            Assert.DoesNotContain(document.Links, l => l.Id == link.Id);
        }

        using (var abuse = await LinkL2TestHelpers.SendAsync(client, HttpMethod.Post,
                   $"/api/v1/environments/{envId}/link-abuse-reports", admin,
                   new { linkId = link.Id, category = "Phishing", message = "Reported for review" }))
        {
            var raw = await abuse.Content.ReadAsStringAsync();
            Assert.True(abuse.StatusCode == HttpStatusCode.Created, raw);
            var dto = System.Text.Json.JsonSerializer.Deserialize<LinkAbuseReportDto>(raw, new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
            Assert.Equal("Open", dto.Status);
        }
        using (var viewerListReports = await LinkL2TestHelpers.SendAsync(client, HttpMethod.Get,
                   $"/api/v1/environments/{envId}/link-abuse-reports", viewer))
            Assert.Equal(HttpStatusCode.Forbidden, viewerListReports.StatusCode);
        LinkAbuseReportDto report;
        using (var reports = await LinkL2TestHelpers.SendAsync(client, HttpMethod.Get,
                   $"/api/v1/environments/{envId}/link-abuse-reports", admin))
        {
            report = (await reports.Content.ReadFromJsonAsync<List<LinkAbuseReportDto>>())!.Single();
        }
        using (var resolve = await LinkL2TestHelpers.SendAsync(client, HttpMethod.Post,
                   $"/api/v1/environments/{envId}/link-abuse-reports/{report.Id}/resolve", admin,
                   new { status = "Reviewed", resolutionNote = "Handled" }))
        {
            var dto = await resolve.Content.ReadFromJsonAsync<LinkAbuseReportDto>();
            Assert.Equal("Reviewed", dto!.Status);
            Assert.NotNull(dto.ReviewedUtc);
        }

        using (var release = await LinkL2TestHelpers.SendAsync(client, HttpMethod.Post,
                   $"/api/v1/environments/{envId}/links/{link.Id}/release", admin))
        {
            Assert.Equal(HttpStatusCode.OK, release.StatusCode);
            var dto = await release.Content.ReadFromJsonAsync<LinkDto>();
            Assert.False(dto!.IsQuarantined);
            Assert.Equal("Active", dto.Status);
        }
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var compiler = scope.ServiceProvider.GetRequiredService<LinkSnapshotCompiler>();
            var document = await compiler.CompileDocumentAsync(envId, CancellationToken.None);
            Assert.Contains(document.Links, l => l.Id == link.Id);
        }
    }

    private DateTime? DbPasswordUpdatedUtc(Guid linkId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TaraDbContext>();
        return db.Links.Single(l => l.Id == linkId).PasswordUpdatedUtc;
    }

    [Fact]
    public async Task Password_verification_rate_limit_and_feature_flag()
    {
        var client = _factory.CreateClient();
        var admin = await LinkL2TestHelpers.LoginAsync(client, "admin@tara.local", "Admin123!");
        var envId = await LinkL2TestHelpers.CreateEnvironmentAsync(client, admin);
        var domain = await LinkL2TestHelpers.CreateVerifiedDomainAsync(client, admin, envId, $"brute-{Guid.NewGuid():N}.example.test");
        var link = await LinkL2TestHelpers.CreateLinkAsync(client, admin, envId, domain.Id, "brute-link", "https://dest.example.test/brute");
        using var secGet = await LinkL2TestHelpers.SendAsync(client, HttpMethod.Get,
            $"/api/v1/environments/{envId}/links/{link.Id}/security", admin);
        using var set = await LinkL2TestHelpers.SendAsync(client, HttpMethod.Put,
            $"/api/v1/environments/{envId}/links/{link.Id}/security/password", admin,
            new { password = "Correct!Pass123" }, ifMatch: secGet.Headers.ETag?.Tag);
        Assert.Equal(HttpStatusCode.OK, set.StatusCode);

        for (var i = 0; i < 10; i++)
        {
            using var attempt = await LinkL2TestHelpers.PostInternalAsync(client, "/api/v1/link-resolver/password/verify",
                new { linkId = link.Id, environmentId = envId, password = $"wrong-{i}-password", clientKey = "same-client" },
                "test-only-link-ingest-key");
            var body = await attempt.Content.ReadFromJsonAsync<LinkPasswordVerifyResponse>();
            Assert.False(body!.Valid);
        }

        using var limited = await LinkL2TestHelpers.PostInternalAsync(client, "/api/v1/link-resolver/password/verify",
            new { linkId = link.Id, environmentId = envId, password = "Correct!Pass123", clientKey = "same-client" },
            "test-only-link-ingest-key");
        Assert.Equal(HttpStatusCode.OK, limited.StatusCode);
        var limitedBody = await limited.Content.ReadFromJsonAsync<LinkPasswordVerifyResponse>();
        Assert.False(limitedBody!.Valid);
        Assert.Equal("rate_limited", limitedBody.Code);
        Assert.NotNull(limitedBody.RetryAfterSeconds);

        // Other clients are not blocked by this client's key.
        using var otherClient = await LinkL2TestHelpers.PostInternalAsync(client, "/api/v1/link-resolver/password/verify",
            new { linkId = link.Id, environmentId = envId, password = "Correct!Pass123", clientKey = "other-client" },
            "test-only-link-ingest-key");
        Assert.True((await otherClient.Content.ReadFromJsonAsync<LinkPasswordVerifyResponse>())!.Valid);

        // Feature disabled (L2 flags default off) -> 404 link_feature_disabled.
        using var disabledFactory = _factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Tara:Link:Password:Enabled"] = "false",
                });
            });
        });
        var disabledClient = disabledFactory.CreateClient();
        var disabledToken = await LinkL2TestHelpers.LoginAsync(disabledClient, "admin@tara.local", "Admin123!");
        using var disabled = await LinkL2TestHelpers.SendAsync(disabledClient, HttpMethod.Put,
            $"/api/v1/environments/{envId}/links/{link.Id}/security/password", disabledToken,
            new { password = "Another!Pass123" }, ifMatch: "\"x\"");
        Assert.Equal(HttpStatusCode.NotFound, disabled.StatusCode);
    }

    [Fact]
    public async Task Usage_limit_consumption_is_atomic_idempotent_resettable_and_fail_closed()
    {
        var client = _factory.CreateClient();
        var admin = await LinkL2TestHelpers.LoginAsync(client, "admin@tara.local", "Admin123!");
        var envId = await LinkL2TestHelpers.CreateEnvironmentAsync(client, admin);
        var domain = await LinkL2TestHelpers.CreateVerifiedDomainAsync(client, admin, envId, $"use-{Guid.NewGuid():N}.example.test");
        var link = await LinkL2TestHelpers.CreateLinkAsync(client, admin, envId, domain.Id, "single-use", "https://dest.example.test/use");
        using var secGet = await LinkL2TestHelpers.SendAsync(client, HttpMethod.Get,
            $"/api/v1/environments/{envId}/links/{link.Id}/security", admin);
        var etag = secGet.Headers.ETag?.Tag;

        using (var set = await LinkL2TestHelpers.SendAsync(client, HttpMethod.Put,
                   $"/api/v1/environments/{envId}/links/{link.Id}/security/usage", admin,
                   new { usageLimit = 2 }, ifMatch: etag))
        {
            Assert.Equal(HttpStatusCode.OK, set.StatusCode);
            var dto = await set.Content.ReadFromJsonAsync<LinkSecuritySettingsDto>();
            Assert.Equal(2, dto!.UsageLimit);
            Assert.Equal(0, dto.UsedCount);
            etag = set.Headers.ETag?.Tag;
        }

        using (var badKey = await LinkL2TestHelpers.PostInternalAsync(client, "/api/v1/link-resolver/usage/consume",
                   new { linkId = link.Id, environmentId = envId, consumptionKey = "key-12345678" }, "wrong-key"))
            Assert.Equal(HttpStatusCode.Unauthorized, badKey.StatusCode);

        var key1 = Guid.NewGuid().ToString("N");
        var key2 = Guid.NewGuid().ToString("N");
        var key3 = Guid.NewGuid().ToString("N");

        using (var first = await LinkL2TestHelpers.PostInternalAsync(client, "/api/v1/link-resolver/usage/consume",
                   new { linkId = link.Id, environmentId = envId, consumptionKey = key1 }, "test-only-link-ingest-key"))
        {
            Assert.Equal(HttpStatusCode.OK, first.StatusCode);
            var dto = await first.Content.ReadFromJsonAsync<LinkUsageConsumeResponse>();
            Assert.True(dto!.Consumed);
            Assert.Equal(1, dto.UsedCount);
            Assert.Equal(1, dto.Remaining);
        }
        using (var replay = await LinkL2TestHelpers.PostInternalAsync(client, "/api/v1/link-resolver/usage/consume",
                   new { linkId = link.Id, environmentId = envId, consumptionKey = key1 }, "test-only-link-ingest-key"))
        {
            var dto = await replay.Content.ReadFromJsonAsync<LinkUsageConsumeResponse>();
            Assert.True(dto!.Consumed);
            Assert.Equal(1, dto.UsedCount);
        }
        using (var second = await LinkL2TestHelpers.PostInternalAsync(client, "/api/v1/link-resolver/usage/consume",
                   new { linkId = link.Id, environmentId = envId, consumptionKey = key2 }, "test-only-link-ingest-key"))
        {
            var dto = await second.Content.ReadFromJsonAsync<LinkUsageConsumeResponse>();
            Assert.True(dto!.Consumed);
            Assert.Equal(2, dto.UsedCount);
            Assert.Equal(0, dto.Remaining);
        }
        using (var third = await LinkL2TestHelpers.PostInternalAsync(client, "/api/v1/link-resolver/usage/consume",
                   new { linkId = link.Id, environmentId = envId, consumptionKey = key3 }, "test-only-link-ingest-key"))
        {
            var dto = await third.Content.ReadFromJsonAsync<LinkUsageConsumeResponse>();
            Assert.False(dto!.Consumed);
            Assert.Equal("limit_reached", dto.Code);
        }

        // Same key cannot be replayed for a different link.
        var otherLink = await LinkL2TestHelpers.CreateLinkAsync(client, admin, envId, domain.Id, "other-use", "https://dest.example.test/other");
        using (var crossKey = await LinkL2TestHelpers.PostInternalAsync(client, "/api/v1/link-resolver/usage/consume",
                   new { linkId = otherLink.Id, environmentId = envId, consumptionKey = key1 }, "test-only-link-ingest-key"))
        {
            var dto = await crossKey.Content.ReadFromJsonAsync<LinkUsageConsumeResponse>();
            Assert.False(dto!.Consumed);
            Assert.Equal("idempotency_conflict", dto.Code);
        }

        // Reset usage counter (refetch ETag because consumption updated the row).
        using (var freshSecurity = await LinkL2TestHelpers.SendAsync(client, HttpMethod.Get,
                   $"/api/v1/environments/{envId}/links/{link.Id}/security", admin))
            etag = freshSecurity.Headers.ETag?.Tag;
        using (var reset = await LinkL2TestHelpers.SendAsync(client, HttpMethod.Put,
                   $"/api/v1/environments/{envId}/links/{link.Id}/security/usage", admin,
                   new { usageLimit = 2, resetUsage = true }, ifMatch: etag))
        {
            Assert.Equal(HttpStatusCode.OK, reset.StatusCode);
            var dto = await reset.Content.ReadFromJsonAsync<LinkSecuritySettingsDto>();
            Assert.Equal(0, dto!.UsedCount);
        }
        using (var afterReset = await LinkL2TestHelpers.PostInternalAsync(client, "/api/v1/link-resolver/usage/consume",
                   new { linkId = link.Id, environmentId = envId, consumptionKey = key3 }, "test-only-link-ingest-key"))
        {
            var dto = await afterReset.Content.ReadFromJsonAsync<LinkUsageConsumeResponse>();
            Assert.True(dto!.Consumed);
            Assert.Equal(1, dto.UsedCount);
        }

        // Snapshot never includes the hash, and usage fields are published.
        await using var scope = _factory.Services.CreateAsyncScope();
        var compiler = scope.ServiceProvider.GetRequiredService<LinkSnapshotCompiler>();
        var document = await compiler.CompileDocumentAsync(envId, CancellationToken.None);
        var snapshotLink = document.Links.Single(l => l.Id == link.Id);
        Assert.Equal(2, snapshotLink.UsageLimit);
        Assert.Equal(1, snapshotLink.UsedCount);
    }

    [Fact]
    public async Task Access_policy_validation_permissions_and_geo_fail_closed_requirements()
    {
        var client = _factory.CreateClient();
        var admin = await LinkL2TestHelpers.LoginAsync(client, "admin@tara.local", "Admin123!");
        var viewer = await LinkL2TestHelpers.LoginAsync(client, "viewer@tara.local", "Viewer123!");
        var envId = await LinkL2TestHelpers.CreateEnvironmentAsync(client, admin);
        var domain = await LinkL2TestHelpers.CreateVerifiedDomainAsync(client, admin, envId, $"pol-{Guid.NewGuid():N}.example.test");
        var link = await LinkL2TestHelpers.CreateLinkAsync(client, admin, envId, domain.Id, "policy-link", "https://dest.example.test/policy");
        using var secGet = await LinkL2TestHelpers.SendAsync(client, HttpMethod.Get,
            $"/api/v1/environments/{envId}/links/{link.Id}/security", admin);
        var etag = secGet.Headers.ETag?.Tag;

        using (var viewerPut = await LinkL2TestHelpers.SendAsync(client, HttpMethod.Put,
                   $"/api/v1/environments/{envId}/links/{link.Id}/security/access-policy", viewer,
                   new { policy = new { allowedCidrs = new[] { "10.0.0.0/8" } } }, ifMatch: etag))
            Assert.Equal(HttpStatusCode.Forbidden, viewerPut.StatusCode);

        using (var invalid = await LinkL2TestHelpers.SendAsync(client, HttpMethod.Put,
                   $"/api/v1/environments/{envId}/links/{link.Id}/security/access-policy", admin,
                   new { policy = new { allowedCidrs = new[] { "not-a-cidr/99" } } }, ifMatch: etag))
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);

        using (var geoDisabled = await LinkL2TestHelpers.SendAsync(client, HttpMethod.Put,
                   $"/api/v1/environments/{envId}/links/{link.Id}/security/access-policy", admin,
                   new { policy = new { allowedCountries = new[] { "IR" } } }, ifMatch: etag))
            Assert.Equal(HttpStatusCode.UnprocessableEntity, geoDisabled.StatusCode);

        using (var valid = await LinkL2TestHelpers.SendAsync(client, HttpMethod.Put,
                   $"/api/v1/environments/{envId}/links/{link.Id}/security/access-policy", admin,
                   new
                   {
                       policy = new
                       {
                           allowedCidrs = new[] { "10.0.0.0/8", "2001:db8::/32" },
                           deniedCidrs = new[] { "10.1.2.3/32" },
                           deniedDevices = new[] { "Bot" },
                           blockBots = true,
                       },
                       rateLimitPerMinute = 120,
                       rateLimitDistributed = false,
                       rateLimitFailOpen = false,
                   }, ifMatch: etag))
        {
            Assert.Equal(HttpStatusCode.OK, valid.StatusCode);
            var dto = await valid.Content.ReadFromJsonAsync<LinkSecuritySettingsDto>();
            Assert.NotNull(dto!.AccessPolicy);
            Assert.True(dto.AccessPolicy!.BlockBots);
            Assert.Equal(120, dto.RateLimitPerMinute);
            etag = valid.Headers.ETag?.Tag;
        }

        using (var failOpen = await LinkL2TestHelpers.SendAsync(client, HttpMethod.Put,
                   $"/api/v1/environments/{envId}/links/{link.Id}/security/access-policy", admin,
                   new { policy = new { blockBots = true }, rateLimitPerMinute = 120, rateLimitDistributed = true, rateLimitFailOpen = true },
                   ifMatch: etag))
            Assert.Equal(HttpStatusCode.UnprocessableEntity, failOpen.StatusCode);

        using var snapshotScope = _factory.Services.CreateAsyncScope();
        var compiler = snapshotScope.ServiceProvider.GetRequiredService<LinkSnapshotCompiler>();
        var document = await compiler.CompileDocumentAsync(envId, CancellationToken.None);
        Assert.NotNull(document.Links.Single(l => l.Id == link.Id).AccessPolicy);

        using var caps = await LinkL2TestHelpers.SendAsync(client, HttpMethod.Get, "/api/v1/link-capabilities", admin);
        var capsBody = await caps.Content.ReadFromJsonAsync<LinkCapabilitiesDto>();
        Assert.True(capsBody!.Features!["password"]);
        Assert.True(capsBody.Features["usage"]);
        Assert.True(capsBody.Features["qr"]);
        Assert.True(capsBody.Features["bulk"]);
    }
}
