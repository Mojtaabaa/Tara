using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TARA.Contracts.Links;
using TARA.Persistence;
using TARA.Persistence.Entities;

namespace TARA.UnitTests.Links;

public sealed class LinkSqlConcurrencyFixture : IDisposable
{
    public string DatabaseName { get; } = $"TaraLinkConcurrency_{Guid.NewGuid():N}";
    public WebApplicationFactory<Program> Factory { get; }

    public LinkSqlConcurrencyFixture()
    {
        var connectionString = $@"Server=(localdb)\mssqllocaldb;Database={DatabaseName};Trusted_Connection=True;TrustServerCertificate=True;Connect Timeout=30";
        Factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:TARA_DB"] = connectionString,
                    ["Tara:UseInMemoryDatabase"] = "false",
                    ["Tara:Pilot:SeedDefaults"] = "false",
                    ["Tara:Integrations:RabbitMq:Enabled"] = "false",
                    ["Tara:Link:Enabled"] = "true",
                    ["Tara:Link:PublicScheme"] = "https",
                    ["Tara:Link:ApiRateLimit:Enabled"] = "false",
                    ["Tara:Link:Analytics:Enabled"] = "true",
                    ["Tara:Link:Analytics:IngestApiKey"] = "test-only-link-ingest-key",
                    ["Tara:Link:Resolver:ApiKey"] = "test-only-link-ingest-key",
                    ["Tara:Link:Qr:Enabled"] = "true",
                    ["Tara:Link:Password:Enabled"] = "true",
                    ["Tara:Link:Usage:Enabled"] = "true",
                    ["Tara:Link:AccessPolicy:Enabled"] = "true",
                    ["Tara:Link:BotDetection:Enabled"] = "true",
                    ["Tara:Link:Bulk:Enabled"] = "true",
                    ["Tara:Link:Retention:Enabled"] = "true",
                    ["Tara:Link:Jobs:WorkerEnabled"] = "false",
                    ["Tara:Link:Analytics:RollupsEnabled"] = "false",
                    ["Tara:Link:Routing:Enabled"] = "true",
                    ["Tara:Link:Routing:ExperimentsEnabled"] = "true",
                    ["Tara:Link:Health:Enabled"] = "true",
                    ["Tara:Link:Health:ProbeWorkerEnabled"] = "false",
                    ["Tara:Jwt:Issuer"] = "TARA",
                    ["Tara:Jwt:Audience"] = "TARA.Console",
                    ["Tara:Jwt:SigningKey"] = "dev-only-signing-key-change-in-production-min-32-chars!!",
                    ["Tara:DevAuth:Users:0:Username"] = "admin@tara.local",
                    ["Tara:DevAuth:Users:0:Password"] = "Admin123!",
                    ["Tara:DevAuth:Users:0:Role"] = "Admin",
                    ["Tara:DevAuth:Users:0:DisplayName"] = "TARA Admin",
                });
            });
        });
    }

    public void Dispose()
    {
        try
        {
            using var scope = Factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<TaraDbContext>();
            db.Database.EnsureDeleted();
        }
        catch
        {
            // Best-effort cleanup of the isolated test database.
        }

        Factory.Dispose();
        try
        {
            SqlConnection.ClearAllPools();
        }
        catch
        {
            // ignore
        }
    }
}

public sealed class LinkConcurrencyTests : IClassFixture<LinkSqlConcurrencyFixture>
{
    private readonly LinkSqlConcurrencyFixture _fixture;

    public LinkConcurrencyTests(LinkSqlConcurrencyFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task Concurrent_custom_slug_creation_allows_exactly_one_link()
    {
        var (envId, domain, token) = await CreateEnvironmentAndDomainAsync();
        var slug = $"race-{Guid.NewGuid():N}"[..20];

        var tasks = Enumerable.Range(0, 20).Select(async i =>
        {
            var client = _fixture.Factory.CreateClient();
            using var request = CreateRequest(HttpMethod.Post, $"/api/v1/environments/{envId}/links", token, new
            {
                title = $"Race {i}",
                domainId = domain.Id,
                slug,
                destinationUrl = $"https://dest.example.test/race/{i}",
            });
            using var response = await client.SendAsync(request);
            return response.StatusCode;
        });
        var statuses = await Task.WhenAll(tasks);

        Assert.Equal(1, statuses.Count(s => s == HttpStatusCode.Created));
        Assert.Equal(19, statuses.Count(s => s == HttpStatusCode.Conflict));
        Assert.Equal(1, await CountLinksWithSlugAsync(domain.Id, slug));
    }

    [Fact]
    public async Task Concurrent_generated_slug_creation_creates_unique_rows_without_collisions()
    {
        var (envId, domain, token) = await CreateEnvironmentAndDomainAsync();
        const int operations = 50;

        var tasks = Enumerable.Range(0, operations).Select(async i =>
        {
            var client = _fixture.Factory.CreateClient();
            using var request = CreateRequest(HttpMethod.Post, $"/api/v1/environments/{envId}/links", token, new
            {
                title = $"Auto {i}",
                domainId = domain.Id,
                destinationUrl = $"https://dest.example.test/auto/{i}",
            });
            using var response = await client.SendAsync(request);
            var body = await response.Content.ReadAsStringAsync();
            return (response.StatusCode, body);
        });
        var results = await Task.WhenAll(tasks);

        Assert.All(results, r => Assert.Equal(HttpStatusCode.Created, r.StatusCode));
        var slugs = results.Select(r => JsonDocument.Parse(r.body).RootElement.GetProperty("slug").GetString()!).ToList();
        Assert.Equal(operations, slugs.Distinct(StringComparer.Ordinal).Count());
        Assert.All(slugs, s => Assert.Equal(8, s.Length));
        using var scope = _fixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TaraDbContext>();
        Assert.Equal(operations, await db.Links.CountAsync(l => l.DomainId == domain.Id));
    }

    [Fact]
    public async Task Concurrent_requests_with_same_idempotency_key_create_one_link_and_replay()
    {
        var (envId, domain, token) = await CreateEnvironmentAndDomainAsync();
        var key = Guid.NewGuid().ToString("N");
        var slug = $"idem-{Guid.NewGuid():N}"[..16];

        var tasks = Enumerable.Range(0, 20).Select(async _ =>
        {
            var client = _fixture.Factory.CreateClient();
            using var request = CreateRequest(HttpMethod.Post, $"/api/v1/environments/{envId}/links", token, new
            {
                title = "Concurrent idempotency",
                domainId = domain.Id,
                slug,
                destinationUrl = "https://dest.example.test/idempotent",
            });
            request.Headers.TryAddWithoutValidation("Idempotency-Key", key);
            using var response = await client.SendAsync(request);
            var body = await response.Content.ReadAsStringAsync();
            var link = response.IsSuccessStatusCode ? JsonSerializer.Deserialize<LinkDto>(body, JsonOptions) : null;
            return (response.StatusCode, Link: link);
        });
        var results = await Task.WhenAll(tasks);

        Assert.Equal(1, results.Count(r => r.StatusCode == HttpStatusCode.Created));
        Assert.Equal(19, results.Count(r => r.StatusCode == HttpStatusCode.OK));
        Assert.Single(results.Select(r => r.Link!.Id).Distinct());
        Assert.Equal(1, await CountLinksWithSlugAsync(domain.Id, slug));
    }

    [Fact]
    public async Task Concurrent_same_idempotency_key_with_different_payload_has_one_winner_and_conflicts()
    {
        var (envId, domain, token) = await CreateEnvironmentAndDomainAsync();
        var key = Guid.NewGuid().ToString("N");

        var tasks = Enumerable.Range(0, 20).Select(async i =>
        {
            var client = _fixture.Factory.CreateClient();
            using var request = CreateRequest(HttpMethod.Post, $"/api/v1/environments/{envId}/links", token, new
            {
                title = $"Payload {i % 2}",
                domainId = domain.Id,
                slug = $"idemp-{i % 2}-{Guid.NewGuid():N}"[..18],
                destinationUrl = $"https://dest.example.test/payload/{i % 2}",
            });
            request.Headers.TryAddWithoutValidation("Idempotency-Key", key);
            using var response = await client.SendAsync(request);
            return response.StatusCode;
        });
        var results = await Task.WhenAll(tasks);

        Assert.Equal(1, results.Count(s => s == HttpStatusCode.Created));
        Assert.Equal(19, results.Count(s => s == HttpStatusCode.Conflict));
        using var scope = _fixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TaraDbContext>();
        Assert.Equal(1, await db.Links.CountAsync(l => l.DomainId == domain.Id));
    }

    [Fact]
    public async Task Concurrent_updates_with_same_etag_prevent_lost_update()
    {
        var (envId, domain, token) = await CreateEnvironmentAndDomainAsync();
        using var admin = _fixture.Factory.CreateClient();
        var created = await CreateLinkAsync(admin, envId, domain.Id, token, $"etag-{Guid.NewGuid():N}"[..14], "https://dest.example.test/original");
        Assert.NotNull(created.ETag);

        var t1 = UpdateAsync(envId, created.Id, token, created.ETag!, "https://dest.example.test/winner-a");
        var t2 = UpdateAsync(envId, created.Id, token, created.ETag!, "https://dest.example.test/winner-b");
        var results = await Task.WhenAll(t1, t2);

        Assert.Equal(1, results.Count(r => r.StatusCode == HttpStatusCode.OK));
        Assert.Equal(1, results.Count(r => r.StatusCode == HttpStatusCode.PreconditionFailed));

        var final = await GetLinkAsync(envId, created.Id, token);
        var allowed = new[] { "https://dest.example.test/winner-a", "https://dest.example.test/winner-b" };
        Assert.Contains(final!.DestinationUrl, allowed);
        var winnerUrl = results.Single(r => r.StatusCode == HttpStatusCode.OK).Body!.DestinationUrl;
        Assert.Equal(winnerUrl, final.DestinationUrl);
    }

    [Fact]
    public async Task Tombstone_create_restore_purge_races_never_allocate_duplicate_slug_and_keep_analytics()
    {
        var (envId, domain, token) = await CreateEnvironmentAndDomainAsync();
        using var admin = _fixture.Factory.CreateClient();
        var slug = $"tomb-{Guid.NewGuid():N}"[..16];
        var original = await CreateLinkAsync(admin, envId, domain.Id, token, slug, "https://dest.example.test/original");

        // Historical analytics event must remain associated with the original LinkId after purge.
        using (var scope = _fixture.Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<TaraDbContext>();
            db.LinkClickEvents.Add(new LinkClickEventRecord
            {
                EventId = Guid.NewGuid(),
                EnvironmentId = envId,
                TenantId = original.TenantId,
                LinkId = original.Id,
                DomainId = domain.Id,
                OccurredUtc = DateTime.UtcNow,
                ReceivedUtc = DateTime.UtcNow,
                Outcome = "Redirected",
                RedirectStatus = 302,
                ResolutionMs = 2,
            });
            await db.SaveChangesAsync();
        }

        using (var delete = await SendAsync(admin, HttpMethod.Delete, $"/api/v1/environments/{envId}/links/{original.Id}", token))
            Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        Assert.Equal(1, await CountLinksWithSlugAsync(domain.Id, slug, includeDeleted: true));

        // While tombstone exists, creating the slug must conflict.
        var blocked = await CreateLinkRawAsync(envId, domain.Id, token, slug);
        Assert.Equal(HttpStatusCode.Conflict, blocked);

        // Race purge with recreate attempts and restore attempts.
        var purgeTask = SendStatusAsync(admin, HttpMethod.Post, $"/api/v1/environments/{envId}/links/{original.Id}/purge", token);
        var restoreTask = SendStatusAsync(admin, HttpMethod.Post, $"/api/v1/environments/{envId}/links/{original.Id}/restore", token);
        var recreateTasks = Enumerable.Range(0, 8).Select(_ => CreateLinkRawAsync(envId, domain.Id, token, slug)).ToArray();
        await Task.WhenAll(new Task<HttpStatusCode>[] { purgeTask, restoreTask }.Concat(recreateTasks));

        var purgeStatus = await purgeTask;
        var restoreStatus = await restoreTask;
        var recreateStatuses = recreateTasks.Select(t => t.Result).ToList();

        Assert.Contains(purgeStatus, new[] { HttpStatusCode.NoContent, HttpStatusCode.Conflict, HttpStatusCode.PreconditionFailed });
        Assert.Contains(restoreStatus, new[] { HttpStatusCode.OK, HttpStatusCode.Conflict, HttpStatusCode.NotFound, HttpStatusCode.PreconditionFailed });
        Assert.All(recreateStatuses, s => Assert.Contains(s, new[] { HttpStatusCode.Created, HttpStatusCode.Conflict }));
        Assert.True(recreateStatuses.Count(s => s == HttpStatusCode.Created) <= 1);

        // Invariant: at most one non-deleted row per (domain, slug), and unique index prevents duplicates overall.
        using (var scope = _fixture.Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<TaraDbContext>();
            var active = await db.Links.CountAsync(l => l.DomainId == domain.Id && l.Slug == slug && l.DeletedUtc == null);
            var all = await db.Links.CountAsync(l => l.DomainId == domain.Id && l.Slug == slug);
            Assert.True(active <= 1);
            Assert.True(all <= 2, $"Expected at most tombstone + recreated row, got {all}.");
            Assert.True(await db.LinkClickEvents.AnyAsync(e => e.LinkId == original.Id));
        }
    }

    [Fact]
    public async Task Concurrent_domain_registration_same_host_allows_only_one_owner_across_tenants_and_environments()
    {
        using var admin = _fixture.Factory.CreateClient();
        var token = await LoginAsync(admin);
        var envA = await CreateEnvironmentAsync(admin, token);
        var envB = await CreateEnvironmentAsync(admin, token);
        var tenantA = await CreateTenantAsync(admin, envA, token, $"tenant-a-{Guid.NewGuid():N}"[..20]);
        var tenantB = await CreateTenantAsync(admin, envA, token, $"tenant-b-{Guid.NewGuid():N}"[..20]);

        var host = $"conflict-{Guid.NewGuid():N}.example.test";
        var sameEnvTasks = new[]
        {
            CreateDomainRawAsync(envA, token, host, tenantA),
            CreateDomainRawAsync(envA, token, host, tenantB),
            CreateDomainRawAsync(envA, token, host, tenantA),
            CreateDomainRawAsync(envA, token, host, tenantB),
        };
        var sameEnvResults = await Task.WhenAll(sameEnvTasks);
        Assert.Equal(1, sameEnvResults.Count(s => s == HttpStatusCode.Created));
        Assert.Equal(3, sameEnvResults.Count(s => s == HttpStatusCode.Conflict));

        var crossHost = $"cross-{Guid.NewGuid():N}.example.test";
        var crossEnvResults = await Task.WhenAll(
            CreateDomainRawAsync(envA, token, crossHost, tenantA),
            CreateDomainRawAsync(envB, token, crossHost, null));
        Assert.Equal(1, crossEnvResults.Count(s => s == HttpStatusCode.Created));
        Assert.Equal(1, crossEnvResults.Count(s => s == HttpStatusCode.Conflict));

        using var scope = _fixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TaraDbContext>();
        Assert.Equal(1, await db.LinkDomains.CountAsync(d => d.Host == host));
        Assert.Equal(1, await db.LinkDomains.CountAsync(d => d.Host == crossHost));
    }

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task Concurrent_sql_single_use_consumption_allows_exact_limit_on_real_sql()
    {
        var (envId, domain, token) = await CreateEnvironmentAndDomainAsync();
        using var admin = _fixture.Factory.CreateClient();
        var link = await CreateLinkAsync(admin, envId, domain.Id, token, $"once-{Guid.NewGuid():N}"[..16], "https://dest.example.test/once");

        using (var secGet = await SendAsync(admin, HttpMethod.Get, $"/api/v1/environments/{envId}/links/{link.Id}/security", token))
        {
            var sec = (await secGet.Content.ReadFromJsonAsync<LinkSecuritySettingsDto>(JsonOptions))!;
            using var set = CreateRequest(HttpMethod.Put, $"/api/v1/environments/{envId}/links/{link.Id}/security/usage", token,
                new { usageLimit = 5 });
            set.Headers.TryAddWithoutValidation("If-Match", sec.ETag);
            using var setResponse = await admin.SendAsync(set);
            setResponse.EnsureSuccessStatusCode();
        }

        var tasks = Enumerable.Range(0, 20).Select(async i =>
        {
            using var client = _fixture.Factory.CreateClient();
            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/link-resolver/usage/consume")
            {
                Content = JsonContent.Create(new
                {
                    linkId = link.Id,
                    environmentId = envId,
                    consumptionKey = $"sql-race-{Guid.NewGuid():N}",
                }),
            };
            request.Headers.TryAddWithoutValidation("X-Tara-Link-Node-Key", "test-only-link-ingest-key");
            using var response = await client.SendAsync(request);
            var body = await response.Content.ReadAsStringAsync();
            Assert.True(response.IsSuccessStatusCode, body);
            return JsonSerializer.Deserialize<LinkUsageConsumeResponse>(body, JsonOptions)!;
        });
        var results = await Task.WhenAll(tasks);
        Assert.Equal(5, results.Count(r => r.Consumed));
        Assert.Equal(15, results.Count(r => !r.Consumed && r.Code == "limit_reached"));

        using var scope = _fixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TaraDbContext>();
        var row = await db.Links.AsNoTracking().FirstAsync(l => l.Id == link.Id);
        Assert.Equal(5, row.UsedCount);
        Assert.Equal(5, await db.LinkUsageConsumptions.CountAsync(c => c.LinkId == link.Id));
    }

    [Fact]
    public async Task Concurrent_sql_same_consumption_key_is_idempotent_and_never_double_spends()
    {
        var (envId, domain, token) = await CreateEnvironmentAndDomainAsync();
        using var admin = _fixture.Factory.CreateClient();
        var link = await CreateLinkAsync(admin, envId, domain.Id, token, $"idemuse-{Guid.NewGuid():N}"[..16], "https://dest.example.test/idem-use");
        using (var secGet = await SendAsync(admin, HttpMethod.Get, $"/api/v1/environments/{envId}/links/{link.Id}/security", token))
        {
            var sec = (await secGet.Content.ReadFromJsonAsync<LinkSecuritySettingsDto>(JsonOptions))!;
            using var set = CreateRequest(HttpMethod.Put, $"/api/v1/environments/{envId}/links/{link.Id}/security/usage", token,
                new { usageLimit = 1 });
            set.Headers.TryAddWithoutValidation("If-Match", sec.ETag);
            using var setResponse = await admin.SendAsync(set);
            setResponse.EnsureSuccessStatusCode();
        }

        var key = $"same-key-{Guid.NewGuid():N}";
        var tasks = Enumerable.Range(0, 20).Select(async _ =>
        {
            using var client = _fixture.Factory.CreateClient();
            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/link-resolver/usage/consume")
            {
                Content = JsonContent.Create(new { linkId = link.Id, environmentId = envId, consumptionKey = key }),
            };
            request.Headers.TryAddWithoutValidation("X-Tara-Link-Node-Key", "test-only-link-ingest-key");
            using var response = await client.SendAsync(request);
            var body = await response.Content.ReadAsStringAsync();
            Assert.True(response.IsSuccessStatusCode, body);
            return JsonSerializer.Deserialize<LinkUsageConsumeResponse>(body, JsonOptions)!;
        });
        var results = await Task.WhenAll(tasks);
        Assert.All(results, r => Assert.True(r.Consumed));
        using var scope = _fixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TaraDbContext>();
        Assert.Equal(1, (await db.Links.AsNoTracking().FirstAsync(l => l.Id == link.Id)).UsedCount);
        Assert.Equal(1, await db.LinkUsageConsumptions.CountAsync(c => c.LinkId == link.Id && c.ConsumptionKey == key));
    }

    private async Task<(Guid EnvId, LinkDomainDto Domain, string Token)> CreateEnvironmentAndDomainAsync()
    {
        using var client = _fixture.Factory.CreateClient();
        var token = await LoginAsync(client);
        var envId = await CreateEnvironmentAsync(client, token);
        var host = $"conc-{Guid.NewGuid():N}.example.test";
        using var create = CreateRequest(HttpMethod.Post, $"/api/v1/environments/{envId}/link-domains", token,
            new { host, verificationMethod = "DnsTxt" });
        using var createdResponse = await client.SendAsync(create);
        createdResponse.EnsureSuccessStatusCode();
        var pending = (await createdResponse.Content.ReadFromJsonAsync<LinkDomainDto>(JsonOptions))!;
        using var verify = CreateRequest(HttpMethod.Post, $"/api/v1/environments/{envId}/link-domains/{pending.Id}/verify", token,
            new { method = "AdminApproval", evidence = "test approval" });
        using var verifyResponse = await client.SendAsync(verify);
        verifyResponse.EnsureSuccessStatusCode();
        var domain = (await verifyResponse.Content.ReadFromJsonAsync<LinkDomainDto>(JsonOptions))!;
        return (envId, domain, token);
    }

    private async Task<string> LoginAsync(HttpClient client)
    {
        using var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { username = "admin@tara.local", password = "Admin123!" });
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return body.GetProperty("accessToken").GetString()!;
    }

    private async Task<Guid> CreateEnvironmentAsync(HttpClient client, string token)
    {
        using var request = CreateRequest(HttpMethod.Post, "/api/v1/environments", token,
            new { name = $"conc-env-{Guid.NewGuid():N}"[..26], isProduction = false });
        using var response = await client.SendAsync(request);
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return body.GetProperty("id").GetGuid();
    }

    private async Task<Guid> CreateTenantAsync(HttpClient client, Guid envId, string token, string externalKey)
    {
        using var request = CreateRequest(HttpMethod.Post, $"/api/v1/environments/{envId}/gateway/tenants", token, new { externalKey });
        using var response = await client.SendAsync(request);
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return body.GetProperty("id").GetGuid();
    }

    private async Task<HttpStatusCode> CreateDomainRawAsync(Guid envId, string token, string host, Guid? tenantId)
    {
        using var client = _fixture.Factory.CreateClient();
        using var request = CreateRequest(HttpMethod.Post, $"/api/v1/environments/{envId}/link-domains", token,
            new { host, tenantId, verificationMethod = "DnsTxt" });
        using var response = await client.SendAsync(request);
        return response.StatusCode;
    }

    private async Task<LinkDto> CreateLinkAsync(HttpClient client, Guid envId, Guid domainId, string token, string slug, string destination)
    {
        using var request = CreateRequest(HttpMethod.Post, $"/api/v1/environments/{envId}/links", token,
            new { title = $"Link {slug}", domainId, slug, destinationUrl = destination });
        using var response = await client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.Created, $"{response.StatusCode}: {body}");
        return JsonSerializer.Deserialize<LinkDto>(body, JsonOptions)!;
    }

    private async Task<HttpStatusCode> CreateLinkRawAsync(Guid envId, Guid domainId, string token, string slug)
    {
        using var client = _fixture.Factory.CreateClient();
        using var request = CreateRequest(HttpMethod.Post, $"/api/v1/environments/{envId}/links", token,
            new { title = "Recreate", domainId, slug, destinationUrl = "https://dest.example.test/recreate" });
        using var response = await client.SendAsync(request);
        return response.StatusCode;
    }

    private async Task<(HttpStatusCode StatusCode, LinkDto? Body)> UpdateAsync(Guid envId, Guid linkId, string token, string etag, string destination)
    {
        using var client = _fixture.Factory.CreateClient();
        using var request = CreateRequest(HttpMethod.Put, $"/api/v1/environments/{envId}/links/{linkId}", token,
            new { destinationUrl = destination });
        request.Headers.TryAddWithoutValidation("If-Match", etag);
        using var response = await client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();
        var dto = response.IsSuccessStatusCode ? JsonSerializer.Deserialize<LinkDto>(body, JsonOptions) : null;
        return (response.StatusCode, dto);
    }

    private async Task<LinkDto?> GetLinkAsync(Guid envId, Guid linkId, string token)
    {
        using var client = _fixture.Factory.CreateClient();
        using var request = CreateRequest(HttpMethod.Get, $"/api/v1/environments/{envId}/links/{linkId}", token);
        using var response = await client.SendAsync(request);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<LinkDto>(JsonOptions);
    }

    private async Task<HttpResponseMessage> SendAsync(HttpClient client, HttpMethod method, string url, string token)
    {
        using var request = CreateRequest(method, url, token);
        return await client.SendAsync(request);
    }

    private async Task<HttpStatusCode> SendStatusAsync(HttpClient client, HttpMethod method, string url, string token)
    {
        using var request = CreateRequest(method, url, token);
        using var response = await client.SendAsync(request);
        return response.StatusCode;
    }

    private static HttpRequestMessage CreateRequest(HttpMethod method, string url, string token, object? body = null)
    {
        var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body is not null)
            request.Content = JsonContent.Create(body);
        return request;
    }

    private async Task<int> CountLinksWithSlugAsync(Guid domainId, string slug, bool includeDeleted = false)
    {
        using var scope = _fixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<TaraDbContext>();
        var query = db.Links.Where(l => l.DomainId == domainId && l.Slug == slug);
        if (!includeDeleted)
            query = query.Where(l => l.DeletedUtc == null);
        return await query.CountAsync();
    }
}
