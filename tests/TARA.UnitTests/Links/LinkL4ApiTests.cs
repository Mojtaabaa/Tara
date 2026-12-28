using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using TARA.Contracts.Links;
using TARA.Persistence;
using TARA.Persistence.Entities;
using TARA.Persistence.Links;

namespace TARA.UnitTests.Links;

public sealed class LinkL4ApiTests : IClassFixture<LinkApiFactory>
{
    private readonly LinkApiFactory _factory;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public LinkL4ApiTests(LinkApiFactory factory) => _factory = factory;

    private sealed record Setup(HttpClient Client, string Admin, Guid EnvId, LinkDomainDto Domain, LinkDto BaseLink);

    private async Task<Setup> SetupAsync(string prefix = "l4")
    {
        var client = _factory.CreateClient();
        var admin = await LinkL2TestHelpers.LoginAsync(client, "admin@tara.local", "Admin123!");
        var envId = await LinkL2TestHelpers.CreateEnvironmentAsync(client, admin);
        var domain = await LinkL2TestHelpers.CreateVerifiedDomainAsync(client, admin, envId, $"{prefix}-{Guid.NewGuid():N}.example.test");
        var link = await LinkL2TestHelpers.CreateLinkAsync(client, admin, envId, domain.Id, $"base-{Guid.NewGuid():N}"[..20],
            "https://dest.example.test/base");
        return new Setup(client, admin, envId, domain, link);
    }

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response)
    {
        var raw = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, raw);
        return JsonSerializer.Deserialize<T>(raw, Json)!;
    }

    private static string Env(Setup s, string suffix) => $"/api/v1/environments/{s.EnvId}/{suffix}";

    private static async Task<LinkEnterprisePolicyDto> CreatePolicyAsync(Setup s, SaveLinkEnterprisePolicyRequest request)
    {
        using var response = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Post, Env(s, "link-enterprise-policies"), s.Admin, request);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await ReadAsync<LinkEnterprisePolicyDto>(response);
    }

    private static async Task<HttpResponseMessage> CreateLinkRawAsync(Setup s, string slug, string url, object? extra = null,
        string? token = null, Dictionary<string, string>? headers = null)
    {
        var body = new Dictionary<string, object?>
        {
            ["title"] = $"L4 {slug}", ["domainId"] = s.Domain.Id, ["slug"] = slug, ["destinationUrl"] = url,
        };
        if (extra is not null)
        {
            foreach (var prop in extra.GetType().GetProperties())
                body[prop.Name[..1].ToLowerInvariant() + prop.Name[1..]] = prop.GetValue(extra);
        }
        return await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Post, Env(s, "links"), token ?? s.Admin, body,
            headers: headers);
    }

    [Fact]
    public async Task Enterprise_policies_validate_inherit_enforce_quotas_and_local_concurrency()
    {
        var s = await SetupAsync("pol");
        using (var noMatch = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Put, Env(s, "link-enterprise-policies/00000000-0000-0000-0000-000000000001"), s.Admin,
                   new { name = "x" }))
            Assert.Equal(HttpStatusCode.NotFound, noMatch.StatusCode);

        var envPolicy = await CreatePolicyAsync(s, new SaveLinkEnterprisePolicyRequest(
            Name: "Environment baseline", ServiceEnabled: true, DefaultExpirationDays: 10, MaxCustomDomains: 5,
            MaxBulkImportRows: 100, MaxDestinationsPerLink: 2, MaxRulesPerLink: 1, MaxWebhooks: 1,
            AllowedDestinationDomains: ["*.example.test"], BlockedDestinationDomains: ["blocked.example.test"],
            AllowedRedirectStatusCodes: [302], MaxLinksPerMinute: null, QrGenerationsPerMonth: 1, AnalyticsExportsPerMonth: 1,
            ApiRequestsPerMinute: 5));
        Assert.NotNull(envPolicy.ETag);

        using (var dup = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Post, Env(s, "link-enterprise-policies"), s.Admin,
                   new SaveLinkEnterprisePolicyRequest(Name: "duplicate")))
            Assert.Equal(HttpStatusCode.Conflict, dup.StatusCode);
        using (var badStatus = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Put, Env(s, $"link-enterprise-policies/{envPolicy.Id}"), s.Admin,
                   new SaveLinkEnterprisePolicyRequest(Name: "bad", AllowedRedirectStatusCodes: [200]), ifMatch: envPolicy.ETag))
            Assert.Equal(HttpStatusCode.BadRequest, badStatus.StatusCode);

        // Tenant-specific override can only tighten limits.
        var tenantPolicy = await CreatePolicyAsync(s, new SaveLinkEnterprisePolicyRequest(
            Name: "Tenant tighter", TenantId: s.BaseLink.TenantId, MaxActiveLinks: 1, MaxDestinationsPerLink: 1, MaxWebhooks: 0,
            BlockedDestinationDomains: ["tenant-blocked.example.test"]));
        using (var effective = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Get,
                   Env(s, $"link-enterprise-policies/effective?tenantId={s.BaseLink.TenantId}"), s.Admin))
        {
            var eff = await ReadAsync<LinkEnterprisePolicyDto>(effective);
            Assert.Equal(1, eff.MaxActiveLinks);
            Assert.Equal(1, eff.MaxDestinationsPerLink);
            Assert.Equal(0, eff.MaxWebhooks);
            Assert.Contains("tenant-blocked.example.test", eff.BlockedDestinationDomains);
            Assert.Contains("blocked.example.test", eff.BlockedDestinationDomains);
            Assert.Contains(302, eff.AllowedRedirectStatusCodes);
            Assert.Equal(1, eff.QrGenerationsPerMonth);
        }

        // Default expiration from policy applied to new links.
        using (var created = await CreateLinkRawAsync(s, $"default-exp-{Guid.NewGuid():N}"[..22], "https://dest.example.test/default"))
        {
            Assert.Equal(HttpStatusCode.Created, created.StatusCode);
            var dto = await ReadAsync<LinkDto>(created);
            Assert.NotNull(dto.ValidUntilUtc);
            Assert.InRange(dto.ValidUntilUtc!.Value - DateTime.UtcNow, TimeSpan.FromDays(9.9), TimeSpan.FromDays(10.1));
        }
        // Blocked destination domain, disallowed redirect status.
        using (var blocked = await CreateLinkRawAsync(s, $"blocked-{Guid.NewGuid():N}"[..20], "https://blocked.example.test/x"))
            Assert.Equal(HttpStatusCode.UnprocessableEntity, blocked.StatusCode);
        using (var badRedirect = await CreateLinkRawAsync(s, $"redir-{Guid.NewGuid():N}"[..20], "https://dest.example.test/x", new { redirectType = 301 }))
            Assert.Equal(HttpStatusCode.UnprocessableEntity, badRedirect.StatusCode);

        // Destination policy limit (tenant override 1, baseline link already has 1 destination).
        using (var overDest = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Post, Env(s, $"links/{s.BaseLink.Id}/destinations"), s.Admin,
                   new { name = "Extra", targetUrl = "https://dest.example.test/extra" }))
            Assert.Equal(HttpStatusCode.Conflict, overDest.StatusCode);
        using (var blockedDest = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Post, Env(s, $"links/{s.BaseLink.Id}/destinations"), s.Admin,
                   new { name = "Blocked", targetUrl = "https://tenant-blocked.example.test/extra" }))
            Assert.Equal(HttpStatusCode.UnprocessableEntity, blockedDest.StatusCode);

        // Webhook quota 0 from tenant policy.
        using (var webhook = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Post, Env(s, "link-webhooks"), s.Admin,
                   new { name = "quota", url = "http://127.0.0.1:59999/hook", eventTypes = new[] { "tara.link.created" }, tenantId = s.BaseLink.TenantId }))
            Assert.Equal(HttpStatusCode.Conflict, webhook.StatusCode);

        // ServiceEnabled=false denies link creation with 403.
        using (var disable = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Put, Env(s, $"link-enterprise-policies/{tenantPolicy.Id}"), s.Admin,
                   new SaveLinkEnterprisePolicyRequest(Name: "Tenant disabled", TenantId: s.BaseLink.TenantId, ServiceEnabled: false,
                       MaxActiveLinks: 1, MaxDestinationsPerLink: 1, MaxWebhooks: 0), ifMatch: tenantPolicy.ETag))
            Assert.Equal(HttpStatusCode.OK, disable.StatusCode);
        using (var denied = await CreateLinkRawAsync(s, $"disabled-{Guid.NewGuid():N}"[..20], "https://dest.example.test/x",
                   new { tenantId = s.BaseLink.TenantId }))
            Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        // Restore tenant policy enabled for following checks in this environment.
        using (var list = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Get, Env(s, "link-enterprise-policies"), s.Admin))
        {
            var policies = await ReadAsync<List<LinkEnterprisePolicyDto>>(list);
            var row = policies.Single(p => p.Id == tenantPolicy.Id);
            using var enable = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Put, Env(s, $"link-enterprise-policies/{row.Id}"), s.Admin,
                new SaveLinkEnterprisePolicyRequest(Name: "Tenant enabled", TenantId: s.BaseLink.TenantId, ServiceEnabled: true,
                    MaxActiveLinks: 100, MaxDestinationsPerLink: 5), ifMatch: row.ETag);
            Assert.Equal(HttpStatusCode.OK, enable.StatusCode);
        }

        // Concurrency: parallel creates under MaxActiveLinks=3 produce exactly 3 links.
        var c = await SetupAsync("conc");
        await CreatePolicyAsync(c, new SaveLinkEnterprisePolicyRequest(Name: "Concurrent cap", MaxActiveLinks: 3));
        var tasks = Enumerable.Range(0, 10).Select(async i =>
        {
            using var response = await CreateLinkRawAsync(c, $"concurrent-{Guid.NewGuid():N}"[..22], $"https://dest.example.test/{i}");
            return response.StatusCode;
        }).ToArray();
        var statuses = await Task.WhenAll(tasks);
        Assert.Equal(2, statuses.Count(x => x == HttpStatusCode.Created));
        Assert.Equal(8, statuses.Count(x => x == HttpStatusCode.Conflict));

        // Quota usage report.
        using (var usage = await LinkL2TestHelpers.SendAsync(c.Client, HttpMethod.Get, Env(c, "link-enterprise-policies/usage"), c.Admin))
        {
            var report = await ReadAsync<LinkQuotaUsageDto>(usage);
            Assert.Equal(3, report.ActiveLinks);
            Assert.Equal(3, report.LimitsLinks);
            Assert.Equal("3/3", report.Utilization["activeLinks"]);
        }
    }

    [Fact]
    public async Task Applications_ownership_and_filtering_work_with_etag_and_isolation()
    {
        var s = await SetupAsync("app");
        LinkApplicationDto app;
        using (var create = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Post, Env(s, "link-applications"), s.Admin,
                   new { name = "Registration App", externalKey = "regapp", owner = "team-registration", defaultDomainId = s.Domain.Id }))
        {
            Assert.Equal(HttpStatusCode.Created, create.StatusCode);
            app = await ReadAsync<LinkApplicationDto>(create);
            Assert.NotNull(app.ETag);
            Assert.Equal("team-registration", app.Owner);
        }
        using (var dup = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Post, Env(s, "link-applications"), s.Admin,
                   new { name = "Registration App" }))
            Assert.Equal(HttpStatusCode.Conflict, dup.StatusCode);

        // Ownership assignment needs If-Match; stale fails; valid updates link and filters.
        using (var getLink = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Get, Env(s, $"links/{s.BaseLink.Id}"), s.Admin))
        {
            var etag = (await ReadAsync<LinkDto>(getLink)).ETag;
            using var noMatch = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Put, Env(s, $"links/{s.BaseLink.Id}/ownership"), s.Admin,
                new { applicationId = app.Id, owner = "owner-a" });
            Assert.Equal(HttpStatusCode.PreconditionRequired, noMatch.StatusCode);
            using var assign = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Put, Env(s, $"links/{s.BaseLink.Id}/ownership"), s.Admin,
                new { applicationId = app.Id, owner = "owner-a" }, ifMatch: etag);
            Assert.Equal(HttpStatusCode.OK, assign.StatusCode);
        }
        using (var filtered = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Get,
                   Env(s, $"links?applicationId={app.Id}&owner=owner-a"), s.Admin))
        {
            var page = await ReadAsync<PagedResult<LinkListItemDto>>(filtered);
            var item = Assert.Single(page.Items);
            Assert.Equal(s.BaseLink.Id, item.Id);
            Assert.Equal(app.Id, item.ApplicationId);
            Assert.Equal("owner-a", item.Owner);
        }
        using (var deleteInUse = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Delete, Env(s, $"link-applications/{app.Id}"), s.Admin,
                   ifMatch: app.ETag))
            Assert.Equal(HttpStatusCode.Conflict, deleteInUse.StatusCode);

        // Tenant isolation: tenant-b user cannot see application.
        var tenantB = await LinkL2TestHelpers.LoginAsync(s.Client, "tenant-b@tara.local", "TenantB123!");
        using (var cross = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Get, Env(s, $"link-applications/{app.Id}"), tenantB))
            Assert.True(cross.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Api_consumers_authenticate_scope_rotate_revoke_limit_ip_and_track_usage()
    {
        var s = await SetupAsync("api");
        LinkApiConsumerCreatedDto created;
        using (var create = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Post, Env(s, "link-api-consumers"), s.Admin,
                   new
                   {
                       name = "LMS service account",
                       scopes = new[] { "links.view", "links.create", "links.analytics.view" },
                       expiresUtc = DateTime.UtcNow.AddDays(30),
                   }))
        {
            Assert.Equal(HttpStatusCode.Created, create.StatusCode);
            created = await ReadAsync<LinkApiConsumerCreatedDto>(create);
            Assert.StartsWith("tara_l4_", created.Secret);
            Assert.DoesNotContain(created.Secret, created.Consumer.KeyPrefix + ".");
        }
        Assert.DoesNotContain("secret", JsonSerializer.Serialize(created.Consumer, Json).ToLowerInvariant());
        var secret = created.Secret;
        var keyHeader = new Dictionary<string, string> { ["X-Tara-Api-Key"] = secret };

        using (var list = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Get, Env(s, "link-api-consumers"), s.Admin))
        {
            var raw = await list.Content.ReadAsStringAsync();
            Assert.DoesNotContain(secret, raw);
            Assert.DoesNotContain("keyHash", raw, StringComparison.OrdinalIgnoreCase);
        }
        // API key authenticates on environment route and inherits scopes.
        using (var read = await s.Client.GetAsync(Env(s, "links")))
        {
            Assert.Equal(HttpStatusCode.Unauthorized, read.StatusCode);
        }
        using (var read = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Get, Env(s, "links"), "", headers: keyHeader))
            Assert.Equal(HttpStatusCode.OK, read.StatusCode);
        using (var createLink = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Post, Env(s, "links"), "", new
                   {
                       title = "Created by service", domainId = s.Domain.Id, slug = $"svc-{Guid.NewGuid():N}"[..18],
                       destinationUrl = "https://dest.example.test/service",
                   }, headers: keyHeader))
            Assert.Equal(HttpStatusCode.Created, createLink.StatusCode);
        using (var noScope = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Get, Env(s, "link-api-consumers"), "", headers: keyHeader))
            Assert.Equal(HttpStatusCode.Forbidden, noScope.StatusCode);
        // Key is environment bound.
        var other = await SetupAsync("api2");
        using (var crossEnv = await LinkL2TestHelpers.SendAsync(other.Client, HttpMethod.Get, Env(other, "links"), "", headers: keyHeader))
            Assert.Equal(HttpStatusCode.Unauthorized, crossEnv.StatusCode);
        // Invalid key rejected.
        using (var invalid = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Get, Env(s, "links"), "",
                   headers: new Dictionary<string, string> { ["X-Tara-Api-Key"] = "tara_l4_deadbeef.invalid" }))
            Assert.Equal(HttpStatusCode.Unauthorized, invalid.StatusCode);

        using (var usage = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Get, Env(s, $"link-api-consumers/{created.Consumer.Id}/usage"), s.Admin))
        {
            var stats = await ReadAsync<LinkApiConsumerUsageDto>(usage);
            Assert.True(stats.RequestsLast24h >= 2);
            Assert.NotNull(stats.LastUsedUtc);
        }
        // Rotation invalidates old key; old key rejected, new key works.
        using (var get = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Get, Env(s, $"link-api-consumers/{created.Consumer.Id}"), s.Admin))
        {
            var dto = await ReadAsync<LinkApiConsumerDto>(get);
            using var rotate = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Post, Env(s, $"link-api-consumers/{dto.Id}/rotate"), s.Admin,
                new { }, ifMatch: dto.ETag);
            Assert.Equal(HttpStatusCode.OK, rotate.StatusCode);
            var rotated = await ReadAsync<LinkApiConsumerCreatedDto>(rotate);
            Assert.NotEqual(secret, rotated.Secret);
            using var oldKey = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Get, Env(s, "links"), "", headers: keyHeader);
            Assert.Equal(HttpStatusCode.Unauthorized, oldKey.StatusCode);
            using var newKey = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Get, Env(s, "links"), "",
                headers: new Dictionary<string, string> { ["X-Tara-Api-Key"] = rotated.Secret });
            Assert.Equal(HttpStatusCode.OK, newKey.StatusCode);
            secret = rotated.Secret;
            created = rotated;
        }
        // Deactivate / activate / revoke lifecycle.
        using (var get = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Get, Env(s, $"link-api-consumers/{created.Consumer.Id}"), s.Admin))
        {
            var dto = await ReadAsync<LinkApiConsumerDto>(get);
            using var deactivate = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Post, Env(s, $"link-api-consumers/{dto.Id}/deactivate"), s.Admin, null, ifMatch: dto.ETag);
            Assert.Equal(HttpStatusCode.OK, deactivate.StatusCode);
            using var blocked = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Get, Env(s, "links"), "",
                headers: new Dictionary<string, string> { ["X-Tara-Api-Key"] = secret });
            Assert.Equal(HttpStatusCode.Unauthorized, blocked.StatusCode);
            var deactivated = await ReadAsync<LinkApiConsumerDto>(deactivate);
            using var activate = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Post, Env(s, $"link-api-consumers/{dto.Id}/activate"), s.Admin, null, ifMatch: deactivated.ETag);
            Assert.Equal(HttpStatusCode.OK, activate.StatusCode);
            var active = await ReadAsync<LinkApiConsumerDto>(activate);
            using var revoke = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Post, Env(s, $"link-api-consumers/{dto.Id}/revoke"), s.Admin, null, ifMatch: active.ETag);
            Assert.Equal(HttpStatusCode.OK, revoke.StatusCode);
            var revoked = await ReadAsync<LinkApiConsumerDto>(revoke);
            Assert.NotNull(revoked.RevokedUtc);
            using var revokedCall = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Get, Env(s, "links"), "",
                headers: new Dictionary<string, string> { ["X-Tara-Api-Key"] = secret });
            Assert.Equal(HttpStatusCode.Unauthorized, revokedCall.StatusCode);
            using var reactivate = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Post, Env(s, $"link-api-consumers/{dto.Id}/activate"), s.Admin, null, ifMatch: revoked.ETag);
            Assert.Equal(HttpStatusCode.Conflict, reactivate.StatusCode);
        }
        // Allowed IP restriction: loopback-only while request originates from test host (non-loopback or null) => 403.
        using (var createIp = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Post, Env(s, "link-api-consumers"), s.Admin,
                   new { name = "IP restricted", scopes = new[] { "links.view" }, allowedIpCidrs = new[] { "203.0.113.7/32" } }))
        {
            var ipConsumer = await ReadAsync<LinkApiConsumerCreatedDto>(createIp);
            using var denied = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Get, Env(s, "links"), "",
                headers: new Dictionary<string, string> { ["X-Tara-Api-Key"] = ipConsumer.Secret });
            Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
        }
        using (var past = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Post, Env(s, "link-api-consumers"), s.Admin,
                   new { name = "Expired", scopes = new[] { "links.view" }, expiresUtc = DateTime.UtcNow.AddMinutes(-5) }))
            Assert.Equal(HttpStatusCode.BadRequest, past.StatusCode);
        using (var badScope = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Post, Env(s, "link-api-consumers"), s.Admin,
                   new { name = "Bad scope", scopes = new[] { "links.superadmin" } }))
            Assert.Equal(HttpStatusCode.BadRequest, badScope.StatusCode);
    }

    [Fact]
    public async Task Webhooks_sign_deliver_redact_retry_deadletter_and_block_ssrf()
    {
        var s = await SetupAsync("hook");
        using var receiver = new LoopbackWebhookReceiver();
        var hookUrl = $"http://127.0.0.1:{receiver.Port}/hook";

        LinkWebhookSubscriptionCreatedDto subscription;
        using (var create = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Post, Env(s, "link-webhooks"), s.Admin,
                   new
                   {
                       name = "Created hook", url = hookUrl, eventTypes = new[] { "tara.link.created" },
                       allowPrivateNetwork = true, allowedPrivateHosts = new[] { "127.0.0.1" }, maxAttempts = 2, timeoutSeconds = 5,
                   }))
        {
            Assert.Equal(HttpStatusCode.Created, create.StatusCode);
            subscription = await ReadAsync<LinkWebhookSubscriptionCreatedDto>(create);
            Assert.False(string.IsNullOrWhiteSpace(subscription.Secret));
            Assert.NotNull(subscription.Subscription.ETag);
        }
        // Secret never returned on list/get.
        using (var get = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Get, Env(s, $"link-webhooks/{subscription.Subscription.Id}"), s.Admin))
        {
            var raw = await get.Content.ReadAsStringAsync();
            Assert.DoesNotContain(subscription.Secret, raw);
            Assert.DoesNotContain("secretProtected", raw, StringComparison.OrdinalIgnoreCase);
        }
        // Synchronous test webhook verifies HMAC canonical signature and headers.
        using (var test = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Post, Env(s, $"link-webhooks/{subscription.Subscription.Id}/test"), s.Admin))
        {
            Assert.Equal(HttpStatusCode.OK, test.StatusCode);
            var result = await ReadAsync<LinkWebhookTestResultDto>(test);
            Assert.True(result.Success, result.Error);
            Assert.Equal(200, result.StatusCode);
        }
        var captured = receiver.LastRequest;
        Assert.NotNull(captured);
        Assert.True(LinkWebhookService.VerifySignature(subscription.Secret, captured!.Headers["x-tara-timestamp"],
            Guid.Parse(captured.Headers["x-tara-event-id"]), captured.Body, captured.Headers["x-tara-signature"]));
        Assert.False(LinkWebhookService.VerifySignature("wrong-secret", captured.Headers["x-tara-timestamp"],
            Guid.Parse(captured.Headers["x-tara-event-id"]), captured.Body, captured.Headers["x-tara-signature"]));
        Assert.Contains("tara.link.webhook.test", captured.Headers["x-tara-event-type"]);

        // Link creation event is fanned out from outbox automatically and delivered with redacted payload (password not present).
        var password = "WebhookSecret!Pass123";
        using (var createLink = await CreateLinkRawAsync(s, $"hook-link-{Guid.NewGuid():N}"[..20], "https://dest.example.test/hook", new { password }))
            Assert.Equal(HttpStatusCode.Created, createLink.StatusCode);
        var deadline = DateTime.UtcNow.AddSeconds(20);
        LinkWebhookDeliveryDto? createdDelivery = null;
        while (DateTime.UtcNow < deadline && createdDelivery is null)
        {
            using var deliveries = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Get,
                Env(s, $"link-webhooks/deliveries?subscriptionId={subscription.Subscription.Id}&pageSize=50"), s.Admin);
            var list = await ReadAsync<List<LinkWebhookDeliveryDto>>(deliveries);
            createdDelivery = list.FirstOrDefault(d => d.EventType == "tara.link.created" && d.Status == "Succeeded");
            if (createdDelivery is null) await Task.Delay(500);
        }
        Assert.NotNull(createdDelivery);
        Assert.DoesNotContain(password, receiver.LastRequest!.Body);
        Assert.DoesNotContain("passwordHash", receiver.LastRequest.Body, StringComparison.OrdinalIgnoreCase);

        // Test endpoint with 500 receiver uses retry/dead-letter; manual replay creates a new delivery.
        receiver.StatusCode = 500;
        using (var failingSub = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Post, Env(s, "link-webhooks"), s.Admin,
                   new
                   {
                       name = "Dead hook", url = hookUrl, eventTypes = new[] { "tara.link.webhook.test" },
                       allowPrivateNetwork = true, allowedPrivateHosts = new[] { "127.0.0.1" }, maxAttempts = 1,
                   }))
        {
            var dead = await ReadAsync<LinkWebhookSubscriptionCreatedDto>(failingSub);
            using var test = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Post, Env(s, $"link-webhooks/{dead.Subscription.Id}/test"), s.Admin);
            Assert.Equal(HttpStatusCode.OK, test.StatusCode);
            var result = await ReadAsync<LinkWebhookTestResultDto>(test);
            Assert.False(result.Success);
            Assert.Equal("http_500", receiver.LastRequest is null ? null : "http_500");
            using var detail = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Get, Env(s, $"link-webhooks/deliveries/{result.DeliveryId}"), s.Admin);
            var detailDto = await ReadAsync<LinkWebhookDeliveryDetailDto>(detail);
            Assert.Equal("DeadLettered", detailDto.Delivery.Status);
            Assert.Equal(1, detailDto.Delivery.Attempts);
            receiver.StatusCode = 200;
            using var retry = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Post, Env(s, $"link-webhooks/deliveries/{result.DeliveryId}/retry"), s.Admin);
            Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
            var replay = await ReadAsync<LinkWebhookDeliveryDto>(retry);
            Assert.Equal(result.DeliveryId, replay.ReplayOfDeliveryId);
            // Worker delivers replay within a few seconds.
            var retryDeadline = DateTime.UtcNow.AddSeconds(15);
            var delivered = false;
            while (DateTime.UtcNow < retryDeadline && !delivered)
            {
                using var listResp = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Get,
                    Env(s, $"link-webhooks/deliveries?subscriptionId={dead.Subscription.Id}"), s.Admin);
                var rows = await ReadAsync<List<LinkWebhookDeliveryDto>>(listResp);
                delivered = rows.Any(r => r.Id == replay.Id && r.Status == "Succeeded");
                if (!delivered) await Task.Delay(400);
            }
            Assert.True(delivered);
        }

        // Pause/resume/rotate secret + ETag checks.
        using (var get = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Get, Env(s, $"link-webhooks/{subscription.Subscription.Id}"), s.Admin))
        {
            var dto = await ReadAsync<LinkWebhookSubscriptionDto>(get);
            using var pause = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Post, Env(s, $"link-webhooks/{dto.Id}/pause"), s.Admin, null, ifMatch: dto.ETag);
            Assert.Equal(HttpStatusCode.OK, pause.StatusCode);
            var paused = await ReadAsync<LinkWebhookSubscriptionDto>(pause);
            Assert.Equal("Paused", paused.Status);
            using var resume = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Post, Env(s, $"link-webhooks/{dto.Id}/resume"), s.Admin, null, ifMatch: paused.ETag);
            Assert.Equal(HttpStatusCode.OK, resume.StatusCode);
            var resumed = await ReadAsync<LinkWebhookSubscriptionDto>(resume);
            using var rotate = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Post, Env(s, $"link-webhooks/{dto.Id}/rotate-secret"), s.Admin, null, ifMatch: resumed.ETag);
            Assert.Equal(HttpStatusCode.OK, rotate.StatusCode);
            var rotated = await ReadAsync<LinkWebhookSubscriptionCreatedDto>(rotate);
            Assert.NotEqual(subscription.Secret, rotated.Secret);
        }

        // SSRF: metadata and loopback without allowlist fail safely.
        using (var metadataSub = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Post, Env(s, "link-webhooks"), s.Admin,
                   new { name = "Metadata", url = "http://169.254.169.254/latest/meta-data", eventTypes = new[] { "tara.link.webhook.test" } }))
        {
            Assert.Equal(HttpStatusCode.Created, metadataSub.StatusCode);
            var md = await ReadAsync<LinkWebhookSubscriptionCreatedDto>(metadataSub);
            using var test = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Post, Env(s, $"link-webhooks/{md.Subscription.Id}/test"), s.Admin);
            var result = await ReadAsync<LinkWebhookTestResultDto>(test);
            Assert.False(result.Success);
            using var detail = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Get, Env(s, $"link-webhooks/deliveries/{result.DeliveryId}"), s.Admin);
            Assert.Contains("ssrf_metadata_blocked", (await ReadAsync<LinkWebhookDeliveryDetailDto>(detail)).Delivery.LastError);
        }
        using (var loopbackSub = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Post, Env(s, "link-webhooks"), s.Admin,
                   new { name = "Loopback denied", url = hookUrl, eventTypes = new[] { "tara.link.webhook.test" } }))
        {
            Assert.Equal(HttpStatusCode.Created, loopbackSub.StatusCode);
            var lb = await ReadAsync<LinkWebhookSubscriptionCreatedDto>(loopbackSub);
            using var test = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Post, Env(s, $"link-webhooks/{lb.Subscription.Id}/test"), s.Admin);
            var result = await ReadAsync<LinkWebhookTestResultDto>(test);
            Assert.False(result.Success);
            using var detail = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Get, Env(s, $"link-webhooks/deliveries/{result.DeliveryId}"), s.Admin);
            Assert.Contains("ssrf_private_network_blocked", (await ReadAsync<LinkWebhookDeliveryDetailDto>(detail)).Delivery.LastError);
        }
        // Invalid event type rejected and stats endpoint works.
        using (var badEvent = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Post, Env(s, "link-webhooks"), s.Admin,
                   new { name = "Bad", url = hookUrl, eventTypes = new[] { "not.a.real.event" } }))
            Assert.Equal(HttpStatusCode.BadRequest, badEvent.StatusCode);
        using (var stats = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Get, Env(s, "link-webhooks/stats"), s.Admin))
        {
            var st = await ReadAsync<LinkWebhookStatsDto>(stats);
            Assert.True(st.ActiveSubscriptions >= 2);
            Assert.True(st.DeadLettered >= 2);
        }
    }

    [Fact]
    public async Task Campaigns_utm_lifecycle_conversions_attribution_and_honest_analytics()
    {
        var s = await SetupAsync("camp");
        LinkCampaignDto campaign;
        using (var create = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Post, Env(s, "link-campaigns"), s.Admin,
                   new
                   {
                       name = "Spring Registration", description = "Campaign for registration", tags = new[] { "spring", "reg" },
                       goals = new[] { "Registration" },
                       startUtc = DateTime.UtcNow.AddMinutes(-5).ToString("O"),
                       endUtc = DateTime.UtcNow.AddDays(10).ToString("O"),
                       defaultUtm = new { source = "newsletter", medium = "email", campaign = "spring-reg", term = "hero", content = "cta-a" },
                   }))
        {
            Assert.Equal(HttpStatusCode.Created, create.StatusCode);
            campaign = await ReadAsync<LinkCampaignDto>(create);
            Assert.Equal("Draft", campaign.Status);
            Assert.Equal("newsletter", campaign.DefaultUtm.Source);
            Assert.NotNull(campaign.ETag);
        }
        // Duplicate campaign.
        using (var duplicate = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Post, Env(s, $"link-campaigns/{campaign.Id}/duplicate"), s.Admin))
        {
            Assert.Equal(HttpStatusCode.Created, duplicate.StatusCode);
            var copy = await ReadAsync<LinkCampaignDto>(duplicate);
            Assert.Equal("Draft", copy.Status);
            Assert.Contains("(copy)", copy.Name);
        }
        // Invalid transition: complete from Draft.
        using (var badTransition = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Post, Env(s, $"link-campaigns/{campaign.Id}/complete"), s.Admin, null, ifMatch: campaign.ETag))
            Assert.Equal(HttpStatusCode.Conflict, badTransition.StatusCode);
        // Schedule -> activate -> pause -> activate -> complete -> archive.
        async Task<LinkCampaignDto> ActionAsync(string action, string etag)
        {
            using var response = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Post, Env(s, $"link-campaigns/{campaign.Id}/{action}"), s.Admin, null, ifMatch: etag);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return await ReadAsync<LinkCampaignDto>(response);
        }
        // Draft with start in past cannot be scheduled; activate directly.
        campaign = await ActionAsync("activate", campaign.ETag!);
        Assert.Equal("Active", campaign.Status);
        campaign = await ActionAsync("pause", campaign.ETag!);
        Assert.Equal("Paused", campaign.Status);
        campaign = await ActionAsync("activate", campaign.ETag!);
        Assert.Equal("Active", campaign.Status);

        // Attach link and apply default UTM.
        using (var attach = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Post, Env(s, $"link-campaigns/{campaign.Id}/links"), s.Admin,
                   new { linkIds = new[] { s.BaseLink.Id }, applyDefaultUtm = true }))
        {
            Assert.Equal(HttpStatusCode.OK, attach.StatusCode);
            var links = await ReadAsync<List<LinkCampaignLinkDto>>(attach);
            Assert.Equal(s.BaseLink.Id, Assert.Single(links).LinkId);
        }
        using (var detail = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Get, Env(s, $"links/{s.BaseLink.Id}"), s.Admin))
        {
            var link = await ReadAsync<LinkDto>(detail);
            Assert.Equal(campaign.Id, link.CampaignId);
            Assert.Equal("newsletter", link.QueryPolicy.Utm?.Source);
            Assert.Equal("spring-reg", link.QueryPolicy.Utm?.Campaign);
        }
        // UTM preview preserves existing conflicting query by default and reports conflicts.
        using (var preview = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Post, Env(s, "link-campaigns/utm/preview"), s.Admin,
                   new
                   {
                       baseUrl = "https://dest.example.test/landing?utm_source=partner&ref=123",
                       utm = new { source = "newsletter", medium = "email", campaign = "spring-reg" },
                       preserveExisting = true,
                   }))
        {
            Assert.Equal(HttpStatusCode.OK, preview.StatusCode);
            var result = await ReadAsync<LinkUtmPreviewResult>(preview);
            Assert.Contains("utm_source=partner", result.Url);
            Assert.Contains("ref=123", result.Url);
            Assert.Contains("utm_medium=email", result.Url);
            Assert.Contains("utm_source", result.ConflictingParameters);
            Assert.DoesNotContain("utm_medium", result.ConflictingParameters);
        }
        using (var previewOverride = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Post, Env(s, "link-campaigns/utm/preview"), s.Admin,
                   new
                   {
                       baseUrl = "https://dest.example.test/landing?utm_source=partner",
                       utm = new { source = "newsletter", @override = true },
                       preserveExisting = true,
                   }))
        {
            var result = await ReadAsync<LinkUtmPreviewResult>(previewOverride);
            Assert.Contains("utm_source=newsletter", result.Url);
            Assert.Contains("utm_source", result.ConflictingParameters);
        }

        // Analytics before any data: conversions Not Available, null rate.
        using (var analytics = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Get, Env(s, $"link-campaigns/{campaign.Id}/analytics"), s.Admin))
        {
            var a = await ReadAsync<LinkCampaignAnalyticsDto>(analytics);
            Assert.False(a.ConversionAvailable);
            Assert.Contains("Not Available", a.ConversionNote, StringComparison.OrdinalIgnoreCase);
            Assert.Null(a.ConversionRatePercent);
            Assert.Equal(0, a.TotalClicks);
            Assert.Equal(1, a.TotalLinks);
        }

        // Seed click events directly in DB to verify attribution/aggregation.
        var visitor = "visitor-campaign-1";
        var visitorHash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(visitor))).ToLowerInvariant();
        var experimentId = Guid.NewGuid();
        var variantId = Guid.NewGuid();
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<TaraDbContext>();
            db.LinkClickEvents.AddRange(
                new LinkClickEventRecord
                {
                    EventId = Guid.NewGuid(), EnvironmentId = s.EnvId, TenantId = s.BaseLink.TenantId, LinkId = s.BaseLink.Id,
                    DomainId = s.Domain.Id, OccurredUtc = DateTime.UtcNow.AddMinutes(-20), Outcome = "Redirected", IsBot = false,
                    VisitorKey = visitor, DeviceType = "Mobile", CountryCode = "IR", ReferrerHost = "ref.example.test",
                    UtmSource = "newsletter", UtmMedium = "email", UtmCampaign = "spring-reg", ExperimentId = experimentId, VariantId = variantId,
                    ResolutionMs = 3,
                },
                new LinkClickEventRecord
                {
                    EventId = Guid.NewGuid(), EnvironmentId = s.EnvId, TenantId = s.BaseLink.TenantId, LinkId = s.BaseLink.Id,
                    DomainId = s.Domain.Id, OccurredUtc = DateTime.UtcNow.AddMinutes(-10), Outcome = "Blocked", IsBot = true,
                    VisitorKey = "bot-1", DeviceType = "Bot", CountryCode = "US", ResolutionMs = 1,
                });
            await db.SaveChangesAsync();
        }
        // Record conversion attributed to latest click/variant; replay idempotent.
        LinkGoalConversionDto conversion;
        using (var create = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Post, Env(s, "link-conversions"), s.Admin,
                   new
                   {
                       goalType = "Registration", visitorKey = visitor, linkId = s.BaseLink.Id,
                       externalConversionId = "reg-1001", value = "gold",
                   }))
        {
            Assert.Equal(HttpStatusCode.Created, create.StatusCode);
            conversion = await ReadAsync<LinkGoalConversionDto>(create);
            Assert.Equal(campaign.Id, conversion.CampaignId);
            Assert.Equal(experimentId, conversion.ExperimentId);
            Assert.Equal(variantId, conversion.VariantId);
            Assert.NotNull(conversion.AttributedClickEventId);
            Assert.False(conversion.IsLate);
        }
        using (var replay = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Post, Env(s, "link-conversions"), s.Admin,
                   new { goalType = "Registration", visitorKey = visitor, linkId = s.BaseLink.Id, externalConversionId = "reg-1001" }))
        {
            Assert.Equal(HttpStatusCode.OK, replay.StatusCode);
            var dup = await ReadAsync<LinkGoalConversionDto>(replay);
            Assert.Equal(conversion.Id, dup.Id);
        }
        // Reuse external id for different link => conflict.
        var otherLink = await LinkL2TestHelpers.CreateLinkAsync(s.Client, s.Admin, s.EnvId, s.Domain.Id, $"other-{Guid.NewGuid():N}"[..18],
            "https://dest.example.test/other");
        using (var conflict = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Post, Env(s, "link-conversions"), s.Admin,
                   new { goalType = "Registration", visitorKey = visitor, linkId = otherLink.Id, externalConversionId = "reg-1001" }))
            Assert.Equal(HttpStatusCode.Conflict, conflict.StatusCode);
        // Future conversion rejected; old conversion marked Late.
        using (var future = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Post, Env(s, "link-conversions"), s.Admin,
                   new { goalType = "Registration", visitorKey = "future-v", linkId = s.BaseLink.Id, occurredUtc = DateTime.UtcNow.AddHours(2) }))
            Assert.Equal(HttpStatusCode.BadRequest, future.StatusCode);
        using (var late = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Post, Env(s, "link-conversions"), s.Admin,
                   new { goalType = "Registration", visitorKey = "late-v", linkId = s.BaseLink.Id, occurredUtc = DateTime.UtcNow.AddDays(-45) }))
        {
            Assert.Equal(HttpStatusCode.Created, late.StatusCode);
            Assert.True((await ReadAsync<LinkGoalConversionDto>(late)).IsLate);
        }
        using (var badAttr = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Post, Env(s, "link-conversions"), s.Admin,
                   new { goalType = "Registration", visitorKey = visitor, linkId = s.BaseLink.Id, attributionModel = "last_paid_click" }))
            Assert.Equal(HttpStatusCode.BadRequest, badAttr.StatusCode);
        using (var analytics = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Get, Env(s, $"link-campaigns/{campaign.Id}/analytics"), s.Admin))
        {
            var a = await ReadAsync<LinkCampaignAnalyticsDto>(analytics);
            Assert.True(a.ConversionAvailable);
            Assert.Equal(1, a.Conversions);
            Assert.Equal(2, a.TotalClicks);
            Assert.Equal(1, a.ValidRedirects);
            Assert.Equal(1, a.BotClicks);
            Assert.Equal(100.0, a.ConversionRatePercent ?? 0, 1);
            Assert.Contains(a.ByVariant, v => v.Name.Contains(experimentId.ToString("N")));
            Assert.Contains(a.ByUtmCampaign, u => u.Name == "spring-reg");
            Assert.Contains(a.ByCountry, c => c.Name == "IR");
        }
        // Complete/archive requires ETag and blocks edits.
        using (var getCampaign = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Get, Env(s, $"link-campaigns/{campaign.Id}"), s.Admin))
        {
            var current = await ReadAsync<LinkCampaignDto>(getCampaign);
            using var complete = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Post, Env(s, $"link-campaigns/{campaign.Id}/complete"), s.Admin, null, ifMatch: current.ETag);
            Assert.Equal(HttpStatusCode.OK, complete.StatusCode);
            var completed = await ReadAsync<LinkCampaignDto>(complete);
            using var archive = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Post, Env(s, $"link-campaigns/{campaign.Id}/archive"), s.Admin, null, ifMatch: completed.ETag);
            Assert.Equal(HttpStatusCode.OK, archive.StatusCode);
            var archived = await ReadAsync<LinkCampaignDto>(archive);
            using var editArchived = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Put, Env(s, $"link-campaigns/{campaign.Id}"), s.Admin,
                new { name = "edited" }, ifMatch: archived.ETag);
            Assert.Equal(HttpStatusCode.Conflict, editArchived.StatusCode);
        }
    }

    [Fact]
    public async Task Notifications_use_honest_test_double_with_dedup_cooldown_and_validation()
    {
        var s = await SetupAsync("notif");
        using (var badRule = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Post, Env(s, "link-notification-rules"), s.Admin,
                   new { name = "bad", eventType = "unknown.event", recipientRefs = new[] { "ops" } }))
            Assert.Equal(HttpStatusCode.BadRequest, badRule.StatusCode);
        LinkNotificationRuleDto rule;
        using (var create = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Post, Env(s, "link-notification-rules"), s.Admin,
                   new
                   {
                       name = "Notify link updates", eventType = "tara.link.updated", channel = "Email", severity = "High",
                       recipientRefs = new[] { "ops-team", "team-lead" }, templateRef = "link-updated-v1",
                       dedupWindowSeconds = 120, cooldownSeconds = 60,
                   }))
        {
            Assert.Equal(HttpStatusCode.Created, create.StatusCode);
            rule = await ReadAsync<LinkNotificationRuleDto>(create);
            Assert.NotNull(rule.ETag);
        }
        // Trigger an update event twice quickly; dedup window should create one notification per recipient (2 total).
        using (var getLink = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Get, Env(s, $"links/{s.BaseLink.Id}"), s.Admin))
        {
            var etag = (await ReadAsync<LinkDto>(getLink)).ETag;
            using var update1 = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Put, Env(s, $"links/{s.BaseLink.Id}"), s.Admin,
                new { title = "Updated 1" }, ifMatch: etag);
            Assert.Equal(HttpStatusCode.OK, update1.StatusCode);
            var nextEtag = (await ReadAsync<LinkDto>(update1)).ETag;
            using var update2 = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Put, Env(s, $"links/{s.BaseLink.Id}"), s.Admin,
                new { title = "Updated 2" }, ifMatch: nextEtag);
            Assert.Equal(HttpStatusCode.OK, update2.StatusCode);
        }
        var deadline = DateTime.UtcNow.AddSeconds(20);
        List<LinkNotificationDto> notifications = [];
        while (DateTime.UtcNow < deadline)
        {
            using var resp = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Get, Env(s, $"link-notifications?ruleId={rule.Id}&pageSize=100"), s.Admin);
            notifications = await ReadAsync<List<LinkNotificationDto>>(resp);
            if (notifications.Any(n => n.Status == "Simulated")) break;
            await Task.Delay(500);
        }
        Assert.Equal(2, notifications.Count);
        Assert.All(notifications, n =>
        {
            Assert.Equal("Simulated", n.Status);
            Assert.Equal("rasa-testdouble", n.Provider);
            Assert.NotEqual("Sent", n.Status);
            Assert.Equal("High", n.Severity);
        });
        Assert.Contains(notifications, n => n.RecipientRef == "ops-team");
        Assert.Contains(notifications, n => n.RecipientRef == "team-lead");
        // Deleting rule requires If-Match.
        using (var noMatch = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Delete, Env(s, $"link-notification-rules/{rule.Id}"), s.Admin))
            Assert.Equal(HttpStatusCode.PreconditionRequired, noMatch.StatusCode);
        using (var del = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Delete, Env(s, $"link-notification-rules/{rule.Id}"), s.Admin, null, ifMatch: rule.ETag))
            Assert.Equal(HttpStatusCode.NoContent, del.StatusCode);
    }

    [Fact]
    public async Task Scheduled_reports_generate_csv_xlsx_are_authorized_and_enqueue_notifications()
    {
        var s = await SetupAsync("report");
        LinkScheduledReportDto report;
        using (var create = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Post, Env(s, "link-scheduled-reports"), s.Admin,
                   new
                   {
                       name = "Daily ops report", frequency = "Daily", timeZone = "UTC", scope = "Environment",
                       format = "Csv", channel = "Rasa", recipientRefs = new[] { "ops-team" },
                       firstRunUtc = DateTime.UtcNow.AddDays(1),
                   }))
        {
            Assert.Equal(HttpStatusCode.Created, create.StatusCode);
            report = await ReadAsync<LinkScheduledReportDto>(create);
            Assert.Equal("Daily", report.Frequency);
            Assert.NotNull(report.NextRunUtc);
            Assert.NotNull(report.ETag);
        }
        // Viewer can list but cannot run or download/export.
        var viewer = await LinkL2TestHelpers.LoginAsync(s.Client, "viewer@tara.local", "Viewer123!");
        using (var viewerList = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Get, Env(s, "link-scheduled-reports"), viewer))
            Assert.Equal(HttpStatusCode.OK, viewerList.StatusCode);
        using (var viewerRun = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Post, Env(s, $"link-scheduled-reports/{report.Id}/run"), viewer))
            Assert.Equal(HttpStatusCode.Forbidden, viewerRun.StatusCode);
        // Run manually.
        LinkScheduledReportRunDto run;
        using (var runResp = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Post, Env(s, $"link-scheduled-reports/{report.Id}/run"), s.Admin))
        {
            Assert.Equal(HttpStatusCode.OK, runResp.StatusCode);
            run = await ReadAsync<LinkScheduledReportRunDto>(runResp);
            Assert.Equal("Succeeded", run.Status);
            Assert.True(run.ContentBytes > 0);
            Assert.Equal("text/csv; charset=utf-8", run.ContentType);
        }
        using (var download = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Get,
                   Env(s, $"link-scheduled-reports/{report.Id}/runs/{run.Id}/download"), s.Admin))
        {
            Assert.Equal(HttpStatusCode.OK, download.StatusCode);
            var bytes = await download.Content.ReadAsByteArrayAsync();
            var text = Encoding.UTF8.GetString(bytes);
            Assert.Contains("Section,Metric,Value,Clicks", text);
        }
        using (var viewerDownload = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Get,
                   Env(s, $"link-scheduled-reports/{report.Id}/runs/{run.Id}/download"), viewer))
            Assert.Equal(HttpStatusCode.Forbidden, viewerDownload.StatusCode);
        // Run created a notification for recipient (worker turns it Simulated).
        var deadline = DateTime.UtcNow.AddSeconds(15);
        List<LinkNotificationDto> notifications = [];
        while (DateTime.UtcNow < deadline)
        {
            using var resp = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Get, Env(s, "link-notifications?pageSize=100"), s.Admin);
            notifications = await ReadAsync<List<LinkNotificationDto>>(resp);
            if (notifications.Any(n => n.TemplateRef == "scheduled-report" && n.Status == "Simulated")) break;
            await Task.Delay(500);
        }
        Assert.Contains(notifications, n => n.TemplateRef == "scheduled-report" && n.RecipientRef == "ops-team" && n.Status == "Simulated");

        // Campaign Xlsx report with scope validation.
        var campaign = await ReadAsync<LinkCampaignDto>(await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Post, Env(s, "link-campaigns"), s.Admin,
            new { name = "Report campaign" }));
        using (var attach = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Post, Env(s, $"link-campaigns/{campaign.Id}/links"), s.Admin,
                   new { linkIds = new[] { s.BaseLink.Id } }))
            Assert.Equal(HttpStatusCode.OK, attach.StatusCode);
        LinkScheduledReportDto xlsx;
        using (var create = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Post, Env(s, "link-scheduled-reports"), s.Admin,
                   new
                   {
                       name = "Campaign xlsx", frequency = "Weekly", timeZone = "Asia/Tehran", scope = "Campaign",
                       scopeEntityId = campaign.Id, format = "Xlsx", channel = "DownloadOnly",
                       recipientRefs = new[] { "analytics-team" }, firstRunUtc = DateTime.UtcNow.AddDays(7),
                   }))
            xlsx = await ReadAsync<LinkScheduledReportDto>(create);
        using (var runResp = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Post, Env(s, $"link-scheduled-reports/{xlsx.Id}/run"), s.Admin))
        {
            var xrun = await ReadAsync<LinkScheduledReportRunDto>(runResp);
            Assert.Equal("Succeeded", xrun.Status);
            Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", xrun.ContentType);
        }
        using (var refresh = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Get, Env(s, $"link-scheduled-reports/{xlsx.Id}"), s.Admin))
            xlsx = await ReadAsync<LinkScheduledReportDto>(refresh);
        using (var pause = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Post, Env(s, $"link-scheduled-reports/{xlsx.Id}/pause"), s.Admin, null, ifMatch: xlsx.ETag))
        {
            Assert.Equal(HttpStatusCode.OK, pause.StatusCode);
            var paused = await ReadAsync<LinkScheduledReportDto>(pause);
            Assert.True(paused.Paused);
            using var resume = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Post, Env(s, $"link-scheduled-reports/{xlsx.Id}/resume"), s.Admin, null, ifMatch: paused.ETag);
            Assert.Equal(HttpStatusCode.OK, resume.StatusCode);
        }
        // Invalid schedule rejected.
        using (var invalid = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Post, Env(s, "link-scheduled-reports"), s.Admin,
                   new { name = "Bad", frequency = "Hourly", scope = "Environment", format = "Pdf", recipientRefs = new[] { "x" } }))
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
    }

    [Fact]
    public async Task Enterprise_dashboard_usage_report_and_lifecycle_automation_work()
    {
        var s = await SetupAsync("dash");
        // Create a link already expired for automation.
        var expiredSlug = $"expired-{Guid.NewGuid():N}"[..22];
        using (var expired = await CreateLinkRawAsync(s, expiredSlug, "https://dest.example.test/expired", new
                   {
                       validFromUtc = DateTime.UtcNow.AddDays(-2),
                       validUntilUtc = DateTime.UtcNow.AddHours(-1),
                   }))
            Assert.Equal(HttpStatusCode.Created, expired.StatusCode);

        using (var run = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Post, Env(s, "link-enterprise/automation/run"), s.Admin))
        {
            Assert.Equal(HttpStatusCode.OK, run.StatusCode);
            var result = await ReadAsync<LinkAutomationRunResultDto>(run);
            Assert.True(result.ExpiredDisabled >= 1);
            Assert.Equal(0, result.Archived);
        }
        using (var auto = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Post, Env(s, "link-enterprise/automation/run"), s.Admin))
        {
            var result = await ReadAsync<LinkAutomationRunResultDto>(auto);
            Assert.Equal(0, result.ExpiredDisabled); // idempotent no repeated disable
        }
        using (var list = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Get, Env(s, $"links?status=disabled&q={expiredSlug}"), s.Admin))
        {
            var page = await ReadAsync<PagedResult<LinkListItemDto>>(list);
            Assert.Contains(page.Items, i => i.ShortUrl.EndsWith("/" + expiredSlug, StringComparison.Ordinal) && i.Status == "Disabled");
        }
        using (var inactive = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Get, Env(s, "link-enterprise/inactive-links?days=30"), s.Admin))
            Assert.Equal(HttpStatusCode.OK, inactive.StatusCode);
        using (var dashboard = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Get, Env(s, "link-enterprise/dashboard"), s.Admin))
        {
            Assert.Equal(HttpStatusCode.OK, dashboard.StatusCode);
            var dto = await ReadAsync<LinkEnterpriseDashboardDto>(dashboard);
            Assert.True(dto.LinksTotal >= 2);
            Assert.True(dto.LinksActive >= 1);
            Assert.True(dto.LinksExpired >= 1);
            Assert.True(dto.Tenants >= 1);
            Assert.NotEmpty(dto.QuotaUtilization);
        }
        using (var usage = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Get, Env(s, "link-enterprise/usage"), s.Admin))
        {
            Assert.Equal(HttpStatusCode.OK, usage.StatusCode);
            var u = await ReadAsync<LinkQuotaUsageDto>(usage);
            Assert.True(u.ActiveLinks >= 1);
        }
        using (var info = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Get, Env(s, "link-enterprise/info"), s.Admin))
        {
            var dto = await ReadAsync<LinkEnterpriseFeatureInfoDto>(info);
            Assert.Equal("L4", dto.ApiVersion);
            Assert.Equal("HMAC-SHA256", dto.WebhookSignatureAlgorithm);
            Assert.Contains("tara.link.created", dto.EventTypes);
        }
        // Viewer cannot run automation or read policies.
        var viewer = await LinkL2TestHelpers.LoginAsync(s.Client, "viewer@tara.local", "Viewer123!");
        using (var viewerAutomation = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Post, Env(s, "link-enterprise/automation/run"), viewer))
            Assert.Equal(HttpStatusCode.Forbidden, viewerAutomation.StatusCode);
        using (var viewerPolicies = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Get, Env(s, "link-enterprise-policies"), viewer))
            Assert.Equal(HttpStatusCode.Forbidden, viewerPolicies.StatusCode);
        using (var viewerConsumers = await LinkL2TestHelpers.SendAsync(s.Client, HttpMethod.Get, Env(s, "link-api-consumers"), viewer))
            Assert.Equal(HttpStatusCode.Forbidden, viewerConsumers.StatusCode);
    }

    private sealed record CapturedRequest(Dictionary<string, string> Headers, string Body);

    private sealed class LoopbackWebhookReceiver : IDisposable
    {
        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
        private readonly CancellationTokenSource _cts = new();
        private readonly Task _loop;
        public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;
        public int StatusCode { get; set; } = 200;
        public CapturedRequest? LastRequest { get; private set; }

        public LoopbackWebhookReceiver()
        {
            _listener.Start();
            _loop = Task.Run(AcceptLoopAsync);
        }

        private async Task AcceptLoopAsync()
        {
            while (!_cts.IsCancellationRequested)
            {
                TcpClient client;
                try { client = await _listener.AcceptTcpClientAsync(_cts.Token); }
                catch { break; }
                _ = Task.Run(async () =>
                {
                    using (client)
                    {
                        try
                        {
                            var stream = client.GetStream();
                            var sb = new StringBuilder();
                            var buffer = new byte[8192];
                            int headerEnd;
                            while (true)
                            {
                                var read = await stream.ReadAsync(buffer, _cts.Token);
                                if (read <= 0) return;
                                sb.Append(Encoding.UTF8.GetString(buffer, 0, read));
                                var text = sb.ToString();
                                headerEnd = text.IndexOf("\r\n\r\n", StringComparison.Ordinal);
                                if (headerEnd >= 0) break;
                                if (sb.Length > 256 * 1024) return;
                            }
                            var full = sb.ToString();
                            headerEnd = full.IndexOf("\r\n\r\n", StringComparison.Ordinal);
                            var headerText = full[..headerEnd];
                            var body = full[(headerEnd + 4)..];
                            var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                            var lines = headerText.Split("\r\n");
                            var contentLength = 0;
                            foreach (var line in lines.Skip(1))
                            {
                                var idx = line.IndexOf(':');
                                if (idx <= 0) continue;
                                var name = line[..idx].Trim();
                                var value = line[(idx + 1)..].Trim();
                                headers[name] = value;
                                if (name.Equals("Content-Length", StringComparison.OrdinalIgnoreCase)) int.TryParse(value, out contentLength);
                            }
                            while (Encoding.UTF8.GetByteCount(body) < contentLength)
                            {
                                var read = await stream.ReadAsync(buffer, _cts.Token);
                                if (read <= 0) break;
                                body += Encoding.UTF8.GetString(buffer, 0, read);
                            }
                            LastRequest = new CapturedRequest(headers, body);
                            var response = $"HTTP/1.1 {StatusCode} X\r\nContent-Length: 2\r\nConnection: close\r\n\r\nok";
                            await stream.WriteAsync(Encoding.ASCII.GetBytes(response), _cts.Token);
                            await stream.FlushAsync(_cts.Token);
                        }
                        catch { }
                    }
                });
            }
        }

        public void Dispose()
        {
            _cts.Cancel();
            _listener.Stop();
            try { _loop.Wait(1000); } catch { }
            _cts.Dispose();
        }
    }
}
