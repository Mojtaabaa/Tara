using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TARA.Persistence;
using TARA.Persistence.Entities;
using TARA.Persistence.Links;

namespace TARA.UnitTests.Links;

[CollectionDefinition("LinkRcSqlSerial", DisableParallelization = true)]
public sealed class LinkRcSqlCollection { }

public sealed class LinkRcSqlFixture : IDisposable
{
    public string DatabaseName { get; } = $"TaraLinkRc_{Guid.NewGuid():N}";
    public string ConnectionString => $@"Server=(localdb)\mssqllocaldb;Database={DatabaseName};Trusted_Connection=True;TrustServerCertificate=True;Connect Timeout=30";
    public WebApplicationFactory<Program> Primary { get; }
    public WebApplicationFactory<Program> Secondary { get; }

    private static readonly Dictionary<string, string?> Overrides = new()
    {
        ["ConnectionStrings__TARA_DB"] = null!, // set in constructor
        ["Tara__UseInMemoryDatabase"] = "false",
        ["Tara__Pilot__SeedDefaults"] = "false",
        ["Tara__Integrations__RabbitMq__Enabled"] = "false",
        ["Tara__Link__Enabled"] = "true",
        ["Tara__Link__PublicScheme"] = "https",
        ["Tara__Link__ApiRateLimit__Enabled"] = "false",
        ["Tara__Link__Analytics__Enabled"] = "false",
        ["Tara__Link__Qr__Enabled"] = "true",
        ["Tara__Link__Password__Enabled"] = "true",
        ["Tara__Link__Usage__Enabled"] = "true",
        ["Tara__Link__AccessPolicy__Enabled"] = "true",
        ["Tara__Link__BotDetection__Enabled"] = "true",
        ["Tara__Link__Bulk__Enabled"] = "true",
        ["Tara__Link__Retention__Enabled"] = "true",
        ["Tara__Link__Jobs__WorkerEnabled"] = "false",
        ["Tara__Link__Routing__Enabled"] = "true",
        ["Tara__Link__Routing__ExperimentsEnabled"] = "true",
        ["Tara__Link__Health__Enabled"] = "true",
        ["Tara__Link__Health__ProbeWorkerEnabled"] = "false",
        ["Tara__Link__Enterprise__Enabled"] = "true",
        ["Tara__Link__Enterprise__PoliciesEnabled"] = "true",
        ["Tara__Link__Enterprise__ApplicationsEnabled"] = "true",
        ["Tara__Link__Enterprise__ApiConsumersEnabled"] = "true",
        ["Tara__Link__Enterprise__WebhooksEnabled"] = "true",
        ["Tara__Link__Enterprise__CampaignsEnabled"] = "true",
        ["Tara__Link__Enterprise__ConversionsEnabled"] = "true",
        ["Tara__Link__Enterprise__NotificationsEnabled"] = "true",
        ["Tara__Link__Enterprise__ScheduledReportsEnabled"] = "true",
        ["Tara__Link__Enterprise__DashboardEnabled"] = "true",
        ["Tara__Link__Enterprise__AutomationEnabled"] = "false",
        ["Tara__Link__Webhooks__SecretEncryptionKey"] = "test-only-rc-webhook-secret-key-32chars!!",
        ["Tara__Link__Webhooks__WorkerIntervalSeconds"] = "60",
        ["Tara__Link__Notifications__WorkerIntervalSeconds"] = "60",
        ["Tara__Link__ScheduledReports__WorkerIntervalSeconds"] = "60",
        ["Tara__Jwt__Issuer"] = "TARA",
        ["Tara__Jwt__Audience"] = "TARA.Console",
        ["Tara__Jwt__SigningKey"] = "dev-only-signing-key-change-in-production-min-32-chars!!",
        ["Tara__DevAuth__Users__0__Username"] = "admin@tara.local",
        ["Tara__DevAuth__Users__0__Password"] = "Admin123!",
        ["Tara__DevAuth__Users__0__Role"] = "Admin",
        ["Tara__DevAuth__Users__0__DisplayName"] = "TARA Admin",
    };

    public LinkRcSqlFixture()
    {
        var previous = Overrides.Keys.ToDictionary(k => k, k => Environment.GetEnvironmentVariable(k));
        try
        {
            foreach (var pair in Overrides)
                Environment.SetEnvironmentVariable(pair.Key, pair.Key == "ConnectionStrings__TARA_DB" ? ConnectionString : pair.Value);
            Primary = CreateFactory();
            using var client = Primary.CreateClient(); // migrate/seed via first host
            Secondary = CreateFactory();
            using var second = Secondary.CreateClient();
        }
        finally
        {
            foreach (var pair in previous)
                Environment.SetEnvironmentVariable(pair.Key, pair.Value);
        }
    }

    private static WebApplicationFactory<Program> CreateFactory() =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder.UseEnvironment("Development"));

    public void Dispose()
    {
        try
        {
            using var scope = Primary.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<TaraDbContext>();
            db.Database.EnsureDeleted();
        }
        catch { /* best-effort isolated DB cleanup */ }
        Primary.Dispose();
        Secondary.Dispose();
        try { SqlConnection.ClearAllPools(); } catch { }
    }
}

[Collection("LinkRcSqlSerial")]
public sealed class LinkRcCoordinationTests : IClassFixture<LinkRcSqlFixture>
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly LinkRcSqlFixture _fixture;

    public LinkRcCoordinationTests(LinkRcSqlFixture fixture) => _fixture = fixture;

    private TaraDbContext NewDbContext()
    {
        var options = new DbContextOptionsBuilder<TaraDbContext>().UseSqlServer(_fixture.ConnectionString).Options;
        return new TaraDbContext(options);
    }

    [Fact]
    public void Secret_protector_key_ring_rotation_is_restart_safe_and_decrypts_legacy_values()
    {
        var oldKey = "test-only-old-webhook-secret-key-32chars!!";
        var newKey = "test-only-new-webhook-secret-key-32chars!!";
        var oldConfig = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Tara:Link:Webhooks:SecretEncryptionKey"] = oldKey,
            ["Tara:Link:Webhooks:SecretEncryptionKeyId"] = "k1",
        }).Build();
        var oldProtector = new LinkSecretProtector(oldConfig);
        var legacyValue = oldProtector.Protect("webhook-secret-value");
        Assert.StartsWith("v2|k1|", legacyValue);

        // Also create a legacy (pre key-id) value as stored by the original L4 release.
        var legacyCombined = Convert.FromBase64String(legacyValue.Split('|', 3)[2]);
        var legacyRaw = Convert.ToBase64String(legacyCombined);

        var newConfig = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Tara:Link:Webhooks:SecretEncryptionKey"] = newKey,
            ["Tara:Link:Webhooks:SecretEncryptionKeyId"] = "k2",
            ["Tara:Link:Webhooks:SecretEncryptionPreviousKeys"] = $"k1={oldKey}",
        }).Build();
        var newProtector = new LinkSecretProtector(newConfig);

        Assert.Equal("webhook-secret-value", newProtector.Unprotect(legacyValue));
        Assert.Equal("webhook-secret-value", newProtector.Unprotect(legacyRaw));
        var rotated = newProtector.Protect("rotated-value");
        Assert.StartsWith("v2|k2|", rotated);
        Assert.Equal("rotated-value", newProtector.Unprotect(rotated));
        var reencrypted = newProtector.Reencrypt(oldProtector.Protect("rotated-value"));
        Assert.StartsWith("v2|k2|", reencrypted);
        Assert.Equal("rotated-value", newProtector.Unprotect(reencrypted));
        Assert.ThrowsAny<System.Security.Cryptography.CryptographicException>(() => newProtector.Unprotect(rotated[..^4] + "AAAA"));
        Assert.Throws<LinkPolicyException>(() => new LinkSecretProtector(new ConfigurationBuilder().Build()).Protect("x"));
    }

    [Fact]
    public async Task Row_claim_is_exclusive_lease_expiry_allows_reclaim_renewal_extends_and_stale_worker_cannot_overwrite()
    {
        var id = Guid.NewGuid();
        await using (var setup = NewDbContext())
        {
            setup.LinkWebhookDeliveries.Add(new LinkWebhookDeliveryRecord
            {
                Id = id, EnvironmentId = Guid.NewGuid(), SubscriptionId = Guid.NewGuid(), EventId = Guid.NewGuid(),
                EventType = "tara.link.created", Payload = "{}", Status = "Pending", MaxAttempts = 6,
                CreatedUtc = DateTime.UtcNow.AddSeconds(-5), NextAttemptUtc = DateTime.UtcNow.AddSeconds(-5),
            });
            await setup.SaveChangesAsync();
        }

        Guid token1;
        Guid token2;
        await using (var db1 = NewDbContext())
        await using (var db2 = NewDbContext())
        {
            var now = DateTime.UtcNow;
            var claimed1 = await LinkWorkClaim.TryClaimWebhookDeliveryAsync(db1, id, now, now.AddSeconds(30), CancellationToken.None);
            Assert.NotNull(claimed1);
            token1 = claimed1!.Value;
            var contended = await LinkWorkClaim.TryClaimWebhookDeliveryAsync(db2, id, now, now.AddSeconds(30), CancellationToken.None);
            Assert.Null(contended);

            // Lease renewal via an independent SQL connection extends the claim and keeps others out.
            var renewed = await LinkWorkClaim.RenewClaimIsolatedAsync(db1, "links", "WebhookDeliveries", id, LinkWorkOwner.Current, token1, now.AddSeconds(90), CancellationToken.None);
            Assert.True(renewed);
            Assert.Null(await LinkWorkClaim.TryClaimWebhookDeliveryAsync(db2, id, now.AddSeconds(60), now.AddSeconds(120), CancellationToken.None));

            // Simulate lease expiry without waiting by backdating ClaimedUntilUtc directly.
            await db1.Database.ExecuteSqlRawAsync("UPDATE [links].[WebhookDeliveries] SET [ClaimedUntilUtc] = @until WHERE [Id] = @id",
                new SqlParameter("@until", now.AddSeconds(-30)), new SqlParameter("@id", id));

            // Old worker loaded the row with token1 before reclaim; keep it tracked for the stale completion attempt.
            var staleWorkerView = await db1.LinkWebhookDeliveries.FirstAsync(d => d.Id == id && d.ClaimToken == token1);

            var claimed2 = await LinkWorkClaim.TryClaimWebhookDeliveryAsync(db2, id, now, now.AddSeconds(60), CancellationToken.None);
            Assert.NotNull(claimed2);
            token2 = claimed2!.Value;
            Assert.NotEqual(token1, token2);
            var winner = await db2.LinkWebhookDeliveries.FirstAsync(d => d.Id == id && d.ClaimToken == token2);
            winner.Status = "Succeeded";
            winner.DeliveredUtc = DateTime.UtcNow;
            winner.NextAttemptUtc = null;
            winner.ClaimedBy = null;
            winner.ClaimToken = null;
            winner.ClaimedUntilUtc = null;
            await db2.SaveChangesAsync();

            staleWorkerView.Status = "Retrying";
            staleWorkerView.NextAttemptUtc = DateTime.UtcNow.AddMinutes(1);
            staleWorkerView.ClaimedBy = null;
            staleWorkerView.ClaimToken = null;
            staleWorkerView.ClaimedUntilUtc = null;
            await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => db1.SaveChangesAsync());
        }

        await using var verify = NewDbContext();
        var final = await verify.LinkWebhookDeliveries.AsNoTracking().FirstAsync(d => d.Id == id);
        Assert.Equal("Succeeded", final.Status);
        Assert.Null(final.ClaimToken);
    }

    [Fact]
    public async Task Worker_lease_table_is_exclusive_across_owners_expires_and_renews()
    {
        await using var dbA = NewDbContext();
        await using var dbB = NewDbContext();
        var leasesA = new LinkWorkerLeaseService(dbA);
        var leasesB = new LinkWorkerLeaseService(dbB);
        var resource = $"lease-test-{Guid.NewGuid():N}";
        var tokenA = await leasesA.TryAcquireAsync("rc-test-worker", resource, TimeSpan.FromMilliseconds(250), CancellationToken.None, "worker-a");
        Assert.NotNull(tokenA);
        Assert.Null(await leasesB.TryAcquireAsync("rc-test-worker", resource, TimeSpan.FromSeconds(30), CancellationToken.None, "worker-b"));
        Assert.True(await leasesA.RenewAsync("rc-test-worker", resource, tokenA!.Value, TimeSpan.FromMilliseconds(250), CancellationToken.None, "worker-a"));
        await Task.Delay(350);
        var tokenB = await leasesB.TryAcquireAsync("rc-test-worker", resource, TimeSpan.FromMilliseconds(500), CancellationToken.None, "worker-b");
        Assert.NotNull(tokenB);
        Assert.NotEqual(tokenA, tokenB);
        Assert.False(await leasesA.RenewAsync("rc-test-worker", resource, tokenA.Value, TimeSpan.FromSeconds(30), CancellationToken.None, "worker-a"));
        await leasesA.ReleaseAsync("rc-test-worker", resource, tokenA.Value, CancellationToken.None, "worker-a"); // stale release no-op
        Assert.Null(await leasesA.TryAcquireAsync("rc-test-worker", resource, TimeSpan.FromSeconds(30), CancellationToken.None, "worker-a"));
        await leasesB.ReleaseAsync("rc-test-worker", resource, tokenB!.Value, CancellationToken.None, "worker-b");
        Assert.NotNull(await leasesA.TryAcquireAsync("rc-test-worker", resource, TimeSpan.FromSeconds(30), CancellationToken.None, "worker-a"));
    }

    [Fact]
    public async Task Concurrent_link_creation_across_two_management_hosts_honors_hard_active_link_quota()
    {
        var (envId, domainId, token) = await CreateEnvDomainPolicyAsync(new { name = "RC link quota", maxActiveLinks = 2 });
        var tasks = Enumerable.Range(0, 10).Select(async i =>
        {
            using var client = (i % 2 == 0 ? _fixture.Primary : _fixture.Secondary).CreateClient();
            using var request = CreateRequest(HttpMethod.Post, $"/api/v1/environments/{envId}/links", token, new
            {
                title = $"RC quota {i}", domainId, slug = $"rcq-{Guid.NewGuid():N}"[..16],
                destinationUrl = $"https://dest.example.test/quota/{i}",
            });
            using var response = await client.SendAsync(request);
            return response.StatusCode;
        });
        var statuses = await Task.WhenAll(tasks);
        Assert.Equal(2, statuses.Count(s => s == HttpStatusCode.Created));
        Assert.All(statuses.Where(s => s != HttpStatusCode.Created), s => Assert.True(s is HttpStatusCode.Conflict or HttpStatusCode.TooManyRequests, s.ToString()));
        using var db = NewDbContext();
        Assert.Equal(2, await db.Links.CountAsync(l => l.EnvironmentId == envId && l.DeletedUtc == null));
    }

    [Fact]
    public async Task Concurrent_domain_creation_across_two_management_hosts_honors_hard_custom_domain_quota()
    {
        var (envId, _, token) = await CreateEnvDomainPolicyAsync(new { name = "RC domain quota", maxCustomDomains = 1 }, createDomain: false);
        var tasks = Enumerable.Range(0, 6).Select(async i =>
        {
            using var client = (i % 2 == 0 ? _fixture.Primary : _fixture.Secondary).CreateClient();
            using var request = CreateRequest(HttpMethod.Post, $"/api/v1/environments/{envId}/link-domains", token, new
            {
                host = $"rcdom-{Guid.NewGuid():N}.example.test", verificationMethod = "DnsTxt",
            });
            using var response = await client.SendAsync(request);
            return response.StatusCode;
        });
        var statuses = await Task.WhenAll(tasks);
        Assert.Equal(1, statuses.Count(s => s == HttpStatusCode.Created));
        Assert.All(statuses.Where(s => s != HttpStatusCode.Created), s => Assert.True(s is HttpStatusCode.Conflict or HttpStatusCode.TooManyRequests, s.ToString()));
        using var db = NewDbContext();
        Assert.Equal(1, await db.LinkDomains.CountAsync(d => d.EnvironmentId == envId && d.DeletedUtc == null));
    }

    [Fact]
    public async Task Concurrent_webhook_creation_across_two_management_hosts_honors_max_webhooks_quota()
    {
        var (envId, _, token) = await CreateEnvDomainPolicyAsync(new { name = "RC webhook quota", maxWebhooks = 1 }, createDomain: false);
        var tasks = Enumerable.Range(0, 6).Select(async i =>
        {
            using var client = (i % 2 == 0 ? _fixture.Primary : _fixture.Secondary).CreateClient();
            using var request = CreateRequest(HttpMethod.Post, $"/api/v1/environments/{envId}/link-webhooks", token, new
            {
                name = $"RC Hook {i}", url = $"https://hooks-{Guid.NewGuid():N}.example.test/hook",
                eventTypes = new[] { "tara.link.created" },
            });
            using var response = await client.SendAsync(request);
            return response.StatusCode;
        });
        var statuses = await Task.WhenAll(tasks);
        Assert.Equal(1, statuses.Count(s => s == HttpStatusCode.Created));
        Assert.All(statuses.Where(s => s != HttpStatusCode.Created), s => Assert.True(s is HttpStatusCode.Conflict or HttpStatusCode.TooManyRequests, s.ToString()));
        using var db = NewDbContext();
        Assert.Equal(1, await db.LinkWebhookSubscriptions.CountAsync(s => s.EnvironmentId == envId));
    }

    [Fact]
    public async Task Configurable_rasa_adapter_blocks_loopback_and_metadata_by_default()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Tara:Integrations:Rasa:Enabled"] = "true",
            ["Tara:Integrations:Rasa:BaseUrl"] = "http://127.0.0.1:59999",
            ["Tara:Integrations:Rasa:TimeoutSeconds"] = "2",
        }).Build();
        var client = new ConfigurableRasaNotificationClient(config);
        var message = new LinkRasaNotificationMessage("Email", "ops-oncall", "default", "subject", "body", "High");
        var loopback = await client.SendAsync(message, CancellationToken.None);
        Assert.False(loopback.Success);
        Assert.False(loopback.Simulated);
        Assert.Contains("ssrf_private_network_blocked", loopback.Error ?? string.Empty);

        var metadataConfig = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Tara:Integrations:Rasa:Enabled"] = "true",
            ["Tara:Integrations:Rasa:BaseUrl"] = "http://169.254.169.254",
            ["Tara:Integrations:Rasa:TimeoutSeconds"] = "2",
        }).Build();
        var metadata = await new ConfigurableRasaNotificationClient(metadataConfig).SendAsync(message, CancellationToken.None);
        Assert.False(metadata.Success);
        Assert.Contains("ssrf_metadata_blocked", metadata.Error ?? string.Empty);
    }

    [Fact]
    public async Task Concurrent_api_consumer_requests_across_two_hosts_honor_shared_per_consumer_quota()
    {
        var (envId, _, token) = await CreateEnvDomainPolicyAsync(new { name = "RC consumer quota", apiRequestsPerMinute = 1 }, createDomain: false);
        string secret;
        using (var admin = _fixture.Primary.CreateClient())
        {
            using var req = CreateRequest(HttpMethod.Post, $"/api/v1/environments/{envId}/link-api-consumers", token, new
            {
                name = "RC Consumer", scopes = new[] { "links.view" },
            });
            using var res = await admin.SendAsync(req);
            var body = await res.Content.ReadAsStringAsync();
            Assert.True(res.StatusCode == HttpStatusCode.Created, $"{res.StatusCode}: {body}");
            secret = JsonDocument.Parse(body).RootElement.GetProperty("secret").GetString()!;
        }

        var tasks = new[]
        {
            SendApiConsumerRequestAsync(_fixture.Primary, envId, secret),
            SendApiConsumerRequestAsync(_fixture.Secondary, envId, secret),
        };
        var statuses = await Task.WhenAll(tasks);
        Assert.Equal(1, statuses.Count(s => s == HttpStatusCode.OK));
        Assert.Equal(1, statuses.Count(s => s == HttpStatusCode.TooManyRequests));
    }

    private static async Task<HttpStatusCode> SendApiConsumerRequestAsync(WebApplicationFactory<Program> factory, Guid envId, string apiKey)
    {
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/environments/{envId}/links?page=1&pageSize=1");
        request.Headers.TryAddWithoutValidation("X-Tara-Api-Key", apiKey);
        using var response = await client.SendAsync(request);
        return response.StatusCode;
    }

    private async Task<(Guid EnvId, Guid DomainId, string Token)> CreateEnvDomainPolicyAsync(object policy, bool createDomain = true)
    {
        using var client = _fixture.Primary.CreateClient();
        var token = await LoginAsync(client);
        using var envReq = CreateRequest(HttpMethod.Post, "/api/v1/environments", token, new { name = $"rc-env-{Guid.NewGuid():N}"[..27], isProduction = false });
        using var envRes = await client.SendAsync(envReq);
        envRes.EnsureSuccessStatusCode();
        var envId = (await envRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var domainId = Guid.Empty;
        if (createDomain)
        {
            var host = $"rc-{Guid.NewGuid():N}.example.test";
            using var dReq = CreateRequest(HttpMethod.Post, $"/api/v1/environments/{envId}/link-domains", token, new { host, verificationMethod = "DnsTxt" });
            using var dRes = await client.SendAsync(dReq);
            dRes.EnsureSuccessStatusCode();
            var pending = await dRes.Content.ReadFromJsonAsync<JsonElement>();
            domainId = pending.GetProperty("id").GetGuid();
            using var vReq = CreateRequest(HttpMethod.Post, $"/api/v1/environments/{envId}/link-domains/{domainId}/verify", token, new { method = "AdminApproval", evidence = "rc test" });
            using var vRes = await client.SendAsync(vReq);
            vRes.EnsureSuccessStatusCode();
        }

        using var pReq = CreateRequest(HttpMethod.Post, $"/api/v1/environments/{envId}/link-enterprise-policies", token, policy);
        using var pRes = await client.SendAsync(pReq);
        var body = await pRes.Content.ReadAsStringAsync();
        Assert.True(pRes.StatusCode == HttpStatusCode.Created, $"{pRes.StatusCode}: {body}");
        return (envId, domainId, token);
    }

    private static async Task<string> LoginAsync(HttpClient client)
    {
        using var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { username = "admin@tara.local", password = "Admin123!" });
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return body.GetProperty("accessToken").GetString()!;
    }

    private static HttpRequestMessage CreateRequest(HttpMethod method, string url, string token, object? body = null)
    {
        var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body is not null) request.Content = JsonContent.Create(body);
        return request;
    }
}
