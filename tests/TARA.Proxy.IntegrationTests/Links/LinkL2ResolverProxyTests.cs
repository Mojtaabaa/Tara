using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TARA.Contracts.Links;
using TARA.LinkResolver;

namespace TARA.Tests.ProxyIntegration.Links;

public sealed class LinkL2ResolverProxyTests
{
    private static readonly Guid EnvId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid TenantId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly Guid DomainId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
    private static readonly Guid NormalId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddd01");
    private static readonly Guid LockedId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddd02");
    private static readonly Guid OnceId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddd03");
    private static readonly Guid BotBlockedId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddd04");
    private static readonly Guid MobileOnlyId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddd05");
    private static readonly Guid GeoId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddd06");
    private static readonly Guid DistId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddd07");
    private static readonly Guid DistOpenId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddd08");
    private static readonly Guid ExhaustedId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddd09");
    private static readonly Guid MultiToggleId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddd10");
    private static readonly Guid MultiQuarantineId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddd11");
    private const string Password = "Correct!Pass123";

    [Fact]
    public async Task Password_form_csrf_rate_limit_grant_and_epoch_revocation()
    {
        using var harness = new Harness();
        var client = harness.Client;
        var protection = harness.Protection;

        using (var get = await Send(client, HttpMethod.Get, "locked", "Mozilla/5.0 (Windows NT 10.0) Chrome/120 Safari/537.36"))
        {
            var body = await get.Content.ReadAsStringAsync();
            Assert.Equal(HttpStatusCode.OK, get.StatusCode);
            Assert.Null(get.Headers.Location);
            Assert.Contains("dir=\"ltr\"", body, StringComparison.Ordinal);
            Assert.Contains("type=\"password\"", body, StringComparison.Ordinal);
            Assert.Contains("TARA", body, StringComparison.Ordinal);
            Assert.Contains("form-action 'self'", get.Headers.GetValues("Content-Security-Policy").Single());
            Assert.Contains("no-store", get.Headers.CacheControl?.ToString(), StringComparison.OrdinalIgnoreCase);
            Assert.Equal(0, protection.PasswordCalls.Count);
        }

        using (var fa = await Send(client, HttpMethod.Get, "locked", "Mozilla/5.0", "fa-IR"))
        {
            var body = await fa.Content.ReadAsStringAsync();
            Assert.Contains("dir=\"rtl\"", body, StringComparison.Ordinal);
            Assert.Contains("تارا", body, StringComparison.Ordinal);
        }

        using (var head = await Send(client, HttpMethod.Head, "locked", "Mozilla/5.0"))
        {
            Assert.Equal(HttpStatusCode.OK, head.StatusCode);
            Assert.Equal(0, (await head.Content.ReadAsByteArrayAsync()).Length);
            Assert.Equal(0, protection.PasswordCalls.Count);
        }

        using (var queryPassword = await Send(client, HttpMethod.Get, "locked?password=leak", "Mozilla/5.0"))
        {
            Assert.Equal(HttpStatusCode.BadRequest, queryPassword.StatusCode);
            Assert.Equal(0, protection.PasswordCalls.Count);
        }

        var csrf = await GetCsrfAsync(client, "locked");
        using (var badCsrf = await PostFormAsync(client, "locked", new Dictionary<string, string>
               {
                   ["__csrf"] = "tampered", ["action"] = "password", ["password"] = Password,
               }, "Mozilla/5.0"))
            Assert.Equal(HttpStatusCode.BadRequest, badCsrf.StatusCode);

        using (var wrong = await PostFormAsync(client, "locked", new Dictionary<string, string>
               {
                   ["__csrf"] = csrf, ["action"] = "password", ["password"] = "WrongPassword1!",
               }, "Mozilla/5.0"))
        {
            Assert.Equal(HttpStatusCode.Unauthorized, wrong.StatusCode);
            Assert.Contains("Incorrect password", await wrong.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        }

        using (var ok = await PostFormAsync(client, "locked", new Dictionary<string, string>
               {
                   ["__csrf"] = csrf, ["action"] = "password", ["password"] = Password,
               }, "Mozilla/5.0"))
        {
            Assert.Equal(HttpStatusCode.SeeOther, ok.StatusCode);
            Assert.Equal("/locked", ok.Headers.Location?.ToString());
            var setCookie = ok.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("tara_link_grant=", StringComparison.Ordinal));
            Assert.Contains("httponly", setCookie, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("path=/locked", setCookie, StringComparison.OrdinalIgnoreCase);
            var grant = setCookie.Split(';')[0];
            using var authorized = await Send(client, HttpMethod.Get, "locked", "Mozilla/5.0",
                cookie: grant);
            Assert.Equal(HttpStatusCode.Found, authorized.StatusCode);
            Assert.Equal("https://dest.example.test/locked", authorized.Headers.Location?.ToString());

            // Rate limit: limit is 3 attempts per minute; wrong+correct already used 2.
            var csrf2 = await GetCsrfAsync(client, "locked");
            using (var third = await PostFormAsync(client, "locked", new Dictionary<string, string>
                   {
                       ["__csrf"] = csrf2, ["action"] = "password", ["password"] = "WrongPassword1!",
                   }, "Mozilla/5.0"))
                Assert.Equal(HttpStatusCode.Unauthorized, third.StatusCode);
            var callsBefore = protection.PasswordCalls.Count;
            var csrf3 = await GetCsrfAsync(client, "locked");
            using (var limited = await PostFormAsync(client, "locked", new Dictionary<string, string>
                   {
                       ["__csrf"] = csrf3, ["action"] = "password", ["password"] = Password,
                   }, "Mozilla/5.0"))
            {
                Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
                Assert.NotNull(limited.Headers.RetryAfter);
                Assert.Equal(callsBefore, protection.PasswordCalls.Count);
            }

            // Password change (new snapshot epoch) invalidates the old grant cookie.
            harness.WriteSnapshot(passwordEpoch: 200);
            harness.Factory.Services.GetRequiredService<LinkResolverPolicyProvider>().Reload();
            using var revoked = await Send(client, HttpMethod.Get, "locked", "Mozilla/5.0", cookie: grant);
            Assert.Equal(HttpStatusCode.OK, revoked.StatusCode);
            Assert.Null(revoked.Headers.Location);
            Assert.Contains("type=\"password\"", await revoked.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task Usage_confirmation_interstitial_atomic_consume_replay_limit_bot_prefetch_and_outage()
    {
        using var harness = new Harness();
        var client = harness.Client;
        var protection = harness.Protection;

        using (var get = await Send(client, HttpMethod.Get, "once", "Mozilla/5.0 (Windows NT 10.0) Chrome/120 Safari/537.36"))
        {
            var body = await get.Content.ReadAsStringAsync();
            Assert.Equal(HttpStatusCode.OK, get.StatusCode);
            Assert.Null(get.Headers.Location);
            Assert.Contains("name=\"action\" value=\"confirm\"", body, StringComparison.Ordinal);
            Assert.Equal(0, protection.UsageCalls.Count); // GET/HEAD/preview never consumes
        }
        using (var head = await Send(client, HttpMethod.Head, "once", "Mozilla/5.0"))
        {
            Assert.Equal(HttpStatusCode.OK, head.StatusCode);
            Assert.Null(head.Headers.Location);
            Assert.Equal(0, protection.UsageCalls.Count);
        }

        var csrf = await GetCsrfAsync(client, "once");
        using (var noConsumeCsrf = await PostFormAsync(client, "once", new Dictionary<string, string>
               {
                   ["__csrf"] = "bad-token", ["action"] = "confirm",
               }, "Mozilla/5.0"))
            Assert.Equal(HttpStatusCode.BadRequest, noConsumeCsrf.StatusCode);
        Assert.Equal(0, protection.UsageCalls.Count);

        using (var botConfirm = await PostFormAsync(client, "once", new Dictionary<string, string>
               {
                   ["__csrf"] = csrf, ["action"] = "confirm",
               }, "Mozilla/5.0 (compatible; Googlebot/2.1; +http://www.google.com/bot.html)"))
        {
            Assert.Equal(HttpStatusCode.Forbidden, botConfirm.StatusCode);
            Assert.Equal(0, protection.UsageCalls.Count);
        }
        using (var previewConfirm = await PostFormAsync(client, "once", new Dictionary<string, string>
               {
                   ["__csrf"] = csrf, ["action"] = "confirm",
               }, "Mozilla/5.0", extraHeaders: new Dictionary<string, string> { ["Purpose"] = "prefetch" }))
        {
            Assert.Equal(HttpStatusCode.Forbidden, previewConfirm.StatusCode);
            Assert.Equal(0, protection.UsageCalls.Count);
        }

        using (var confirm = await PostFormAsync(client, "once", new Dictionary<string, string>
               {
                   ["__csrf"] = csrf, ["action"] = "confirm",
               }, "Mozilla/5.0 (Windows NT 10.0) Chrome/120 Safari/537.36"))
        {
            Assert.Equal(HttpStatusCode.SeeOther, confirm.StatusCode);
            Assert.Equal("https://dest.example.test/once", confirm.Headers.Location?.ToString());
            Assert.Equal(1, protection.UsageCalls.Count);
            Assert.Equal(64, protection.UsageCalls[0].Length);
        }

        // Same signed confirmation token is idempotent (same consumption key) and does not double-consume.
        await harness.ConsumeAsync(csrf, OnceId, "Mozilla/5.0 (Windows NT 10.0) Chrome/120 Safari/537.36", HttpStatusCode.SeeOther);
        Assert.Equal(1, protection.SuccessfulConsumptions);

        // New confirmation token after limit reached -> 410 limit_reached.
        var csrf2 = await GetCsrfAsync(client, "once");
        using (var exhausted = await PostFormAsync(client, "once", new Dictionary<string, string>
               {
                   ["__csrf"] = csrf2, ["action"] = "confirm",
               }, "Mozilla/5.0 (Windows NT 10.0) Chrome/120 Safari/537.36"))
        {
            Assert.Equal(HttpStatusCode.Gone, exhausted.StatusCode);
            Assert.Contains("usage limit", await exhausted.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
        }

        // Snapshot already exhausted -> 410 without consuming.
        var before = protection.UsageCalls.Count;
        using (var snapExhausted = await Send(client, HttpMethod.Get, "exhausted", "Mozilla/5.0"))
        {
            Assert.Equal(HttpStatusCode.Gone, snapExhausted.StatusCode);
            Assert.Equal(before, protection.UsageCalls.Count);
        }
    }

    [Fact]
    public async Task Usage_confirmation_fails_closed_when_management_unavailable()
    {
        using var harness = new Harness();
        harness.Protection.ReturnNullForUsage = true;
        var csrf = await GetCsrfAsync(harness.Client, "once");
        using var response = await PostFormAsync(harness.Client, "once", new Dictionary<string, string>
        {
            ["__csrf"] = csrf, ["action"] = "confirm",
        }, "Mozilla/5.0");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [Fact]
    public async Task Access_policies_bot_blocking_and_geo_fail_closed()
    {
        using var harness = new Harness();
        var client = harness.Client;

        using (var blockedBot = await Send(client, HttpMethod.Get, "bot-blocked", "Mozilla/5.0 (compatible; Googlebot/2.1; +http://www.google.com/bot.html)"))
            Assert.Equal(HttpStatusCode.Forbidden, blockedBot.StatusCode);
        using (var allowedHuman = await Send(client, HttpMethod.Get, "bot-blocked", "Mozilla/5.0 (Windows NT 10.0) Chrome/120 Safari/537.36"))
            Assert.Equal(HttpStatusCode.Found, allowedHuman.StatusCode);

        using (var desktopDenied = await Send(client, HttpMethod.Get, "mobile-only", "Mozilla/5.0 (Windows NT 10.0) Chrome/120 Safari/537.36"))
            Assert.Equal(HttpStatusCode.Forbidden, desktopDenied.StatusCode);
        using (var iphoneAllowed = await Send(client, HttpMethod.Get, "mobile-only", "Mozilla/5.0 (iPhone; CPU iPhone OS 17_0 like Mac OS X) Mobile/15E148 Safari/604.1"))
            Assert.Equal(HttpStatusCode.Found, iphoneAllowed.StatusCode);

        using (var geoUnavailable = await Send(client, HttpMethod.Get, "geo-link", "Mozilla/5.0 (Windows NT 10.0) Chrome/120 Safari/537.36"))
        {
            Assert.Equal(HttpStatusCode.ServiceUnavailable, geoUnavailable.StatusCode);
            Assert.Contains("GeoIP service unavailable", await geoUnavailable.Content.ReadAsStringAsync(), StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task Distributed_rate_limit_only_for_opted_in_links_fail_closed_or_explicit_fail_open()
    {
        using var harness = new Harness(allowFailOpen: true);
        var client = harness.Client;
        var limiter = harness.Distributed;

        using (var normal = await Send(client, HttpMethod.Get, "open", "Mozilla/5.0"))
            Assert.Equal(HttpStatusCode.Found, normal.StatusCode);
        Assert.Equal(0, limiter.Calls);

        limiter.Allowed = true;
        using (var dist1 = await Send(client, HttpMethod.Get, "dist", "Mozilla/5.0"))
            Assert.Equal(HttpStatusCode.Found, dist1.StatusCode);
        Assert.Equal(1, limiter.Calls);
        Assert.Contains(DistId.ToString("N"), limiter.LastKey, StringComparison.OrdinalIgnoreCase);

        limiter.Allowed = false;
        using (var distLimited = await Send(client, HttpMethod.Get, "dist", "Mozilla/5.0"))
        {
            Assert.Equal(HttpStatusCode.TooManyRequests, distLimited.StatusCode);
            Assert.NotNull(distLimited.Headers.RetryAfter);
        }

        limiter.Unavailable = true;
        limiter.Allowed = false;
        using (var failClosed = await Send(client, HttpMethod.Get, "dist", "Mozilla/5.0"))
            Assert.Equal(HttpStatusCode.ServiceUnavailable, failClosed.StatusCode);

        using (var failOpen = await Send(client, HttpMethod.Get, "dist-open", "Mozilla/5.0"))
            Assert.Equal(HttpStatusCode.Found, failOpen.StatusCode);
    }

    [Fact]
    public async Task Multi_node_single_use_and_snapshot_quarantine_disable_share_authoritative_state()
    {
        var shared = new FakeProtectionClient();
        using var nodeA = new Harness(sharedProtection: shared);
        using var nodeB = new Harness(sharedProtection: shared);

        var csrfA = await GetCsrfAsync(nodeA.Client, "once");
        var csrfB = await GetCsrfAsync(nodeB.Client, "once");
        Assert.NotEqual(csrfA, csrfB);

        using (var first = await PostFormAsync(nodeA.Client, "once", new Dictionary<string, string>
               {
                   ["__csrf"] = csrfA, ["action"] = "confirm",
               }, "Mozilla/5.0 (Windows NT 10.0) Chrome/120 Safari/537.36"))
        {
            Assert.Equal(HttpStatusCode.SeeOther, first.StatusCode);
            Assert.Contains("no-store", first.Headers.CacheControl?.ToString(), StringComparison.OrdinalIgnoreCase);
        }

        using (var second = await PostFormAsync(nodeB.Client, "once", new Dictionary<string, string>
               {
                   ["__csrf"] = csrfB, ["action"] = "confirm",
               }, "Mozilla/5.0 (Windows NT 10.0) Chrome/120 Safari/537.36"))
        {
            Assert.Equal(HttpStatusCode.Gone, second.StatusCode);
            Assert.Contains("no-store", second.Headers.CacheControl?.ToString(), StringComparison.OrdinalIgnoreCase);
        }

        // Same signed confirmation token is idempotent across nodes (same consumption key), no extra use.
        using (var replayOnOtherNode = await PostFormAsync(nodeB.Client, "once", new Dictionary<string, string>
               {
                   ["__csrf"] = csrfA, ["action"] = "confirm",
               }, "Mozilla/5.0 (Windows NT 10.0) Chrome/120 Safari/537.36"))
            Assert.Equal(HttpStatusCode.SeeOther, replayOnOtherNode.StatusCode);
        Assert.Equal(1, shared.SuccessfulConsumptions);

        // Both nodes serve link initially; then disabled config propagation and snapshot quarantine exclusion.
        using (var a1 = await Send(nodeA.Client, HttpMethod.Get, "multi-toggle", "Mozilla/5.0"))
            Assert.Equal(HttpStatusCode.Found, a1.StatusCode);
        using (var b1 = await Send(nodeB.Client, HttpMethod.Get, "multi-toggle", "Mozilla/5.0"))
            Assert.Equal(HttpStatusCode.Found, b1.StatusCode);
        using (var q1 = await Send(nodeA.Client, HttpMethod.Get, "multi-quarantine", "Mozilla/5.0"))
            Assert.Equal(HttpStatusCode.Found, q1.StatusCode);
        using (var q2 = await Send(nodeB.Client, HttpMethod.Get, "multi-quarantine", "Mozilla/5.0"))
            Assert.Equal(HttpStatusCode.Found, q2.StatusCode);
        nodeA.WriteSnapshot(multiEnabled: false, includeQuarantined: false);
        nodeB.WriteSnapshot(multiEnabled: false, includeQuarantined: false);
        nodeA.Factory.Services.GetRequiredService<LinkResolverPolicyProvider>().Reload();
        nodeB.Factory.Services.GetRequiredService<LinkResolverPolicyProvider>().Reload();
        using (var a2 = await Send(nodeA.Client, HttpMethod.Get, "multi-toggle", "Mozilla/5.0"))
            Assert.Equal(HttpStatusCode.Gone, a2.StatusCode);
        using (var b2 = await Send(nodeB.Client, HttpMethod.Get, "multi-toggle", "Mozilla/5.0"))
            Assert.Equal(HttpStatusCode.Gone, b2.StatusCode);
        using (var q3 = await Send(nodeA.Client, HttpMethod.Get, "multi-quarantine", "Mozilla/5.0"))
            Assert.Equal(HttpStatusCode.NotFound, q3.StatusCode);
        using (var q4 = await Send(nodeB.Client, HttpMethod.Get, "multi-quarantine", "Mozilla/5.0"))
            Assert.Equal(HttpStatusCode.NotFound, q4.StatusCode);
    }

    [Fact]
    public async Task Disconnect_after_commit_fails_closed_and_does_not_reuse_consumed_link()
    {
        using var harness = new Harness();
        harness.Protection.ReturnNullAfterCommit = true;
        var csrf = await GetCsrfAsync(harness.Client, "once");
        using (var uncertain = await PostFormAsync(harness.Client, "once", new Dictionary<string, string>
               {
                   ["__csrf"] = csrf, ["action"] = "confirm",
               }, "Mozilla/5.0 (Windows NT 10.0) Chrome/120 Safari/537.36"))
        {
            Assert.Equal(HttpStatusCode.ServiceUnavailable, uncertain.StatusCode);
            Assert.Contains("no-store", uncertain.Headers.CacheControl?.ToString(), StringComparison.OrdinalIgnoreCase);
        }
        Assert.Equal(1, harness.Protection.SuccessfulConsumptions);
        var csrf2 = await GetCsrfAsync(harness.Client, "once");
        using (var retryNewToken = await PostFormAsync(harness.Client, "once", new Dictionary<string, string>
               {
                   ["__csrf"] = csrf2, ["action"] = "confirm",
               }, "Mozilla/5.0 (Windows NT 10.0) Chrome/120 Safari/537.36"))
        {
            Assert.Equal(HttpStatusCode.Gone, retryNewToken.StatusCode);
        }
        Assert.Equal(1, harness.Protection.SuccessfulConsumptions);
    }

    private static async Task<HttpResponseMessage> Send(
        HttpClient client, HttpMethod method, string path, string userAgent, string? acceptLanguage = null,
        string? cookie = null)
    {
        var request = new HttpRequestMessage(method, $"http://go.example.test/{path}");
        request.Headers.Host = "go.example.test";
        request.Headers.TryAddWithoutValidation("User-Agent", userAgent);
        if (!string.IsNullOrEmpty(acceptLanguage))
            request.Headers.TryAddWithoutValidation("Accept-Language", acceptLanguage);
        if (!string.IsNullOrEmpty(cookie))
            request.Headers.TryAddWithoutValidation("Cookie", cookie);
        return await client.SendAsync(request);
    }

    private static async Task<HttpResponseMessage> PostFormAsync(
        HttpClient client, string path, Dictionary<string, string> form, string userAgent,
        Dictionary<string, string>? extraHeaders = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, $"http://go.example.test/{path}")
        {
            Content = new FormUrlEncodedContent(form),
        };
        request.Headers.Host = "go.example.test";
        request.Headers.TryAddWithoutValidation("User-Agent", userAgent);
        if (extraHeaders is not null)
        {
            foreach (var pair in extraHeaders)
                request.Headers.TryAddWithoutValidation(pair.Key, pair.Value);
        }
        return await client.SendAsync(request);
    }

    private static async Task<string> GetCsrfAsync(HttpClient client, string slug)
    {
        using var get = await Send(client, HttpMethod.Get, slug, "Mozilla/5.0 (Windows NT 10.0) Chrome/120 Safari/537.36");
        var html = await get.Content.ReadAsStringAsync();
        var match = Regex.Match(html, "name=\"__csrf\" value=\"([^\"]+)\"");
        Assert.True(match.Success, html);
        return match.Groups[1].Value;
    }

    private sealed class Harness : IDisposable
    {
        private readonly string _linksFile;
        public ProxyFactory Factory { get; }
        public HttpClient Client { get; }
        public FakeProtectionClient Protection { get; }
        public FakeDistributedLimiter Distributed { get; } = new();

        public Harness(bool allowFailOpen = false, FakeProtectionClient? sharedProtection = null)
        {
            Protection = sharedProtection ?? new FakeProtectionClient();
            _linksFile = Path.Combine(Path.GetTempPath(), $"tara-l2-links-{Guid.NewGuid():N}.json");
            WriteSnapshot();
            Factory = new ProxyFactory(_linksFile, Protection, Distributed, allowFailOpen);
            Client = Factory.CreateClient(new WebApplicationFactoryClientOptions
            {
                AllowAutoRedirect = false,
                HandleCookies = false,
                BaseAddress = new Uri("http://127.0.0.1"),
            });
        }

        public void WriteSnapshot(long passwordEpoch = 100, bool multiEnabled = true, bool includeQuarantined = true)
        {
            var links = new List<LinkResolverLink>
            {
                new(NormalId, DomainId, TenantId, "open", "https://dest.example.test/open", 302, true, false, null, null,
                    new LinkResolverQueryPolicy("None", [], new Dictionary<string, string>(), null)),
                new(LockedId, DomainId, TenantId, "locked", "https://dest.example.test/locked", 302, true, false, null, null,
                    new LinkResolverQueryPolicy("None", [], new Dictionary<string, string>(), null),
                    HasPassword: true, PasswordUpdatedTicks: passwordEpoch),
                new(OnceId, DomainId, TenantId, "once", "https://dest.example.test/once", 302, true, false, null, null,
                    new LinkResolverQueryPolicy("None", [], new Dictionary<string, string>(), null),
                    UsageLimit: 1, UsedCount: 0),
                new(BotBlockedId, DomainId, TenantId, "bot-blocked", "https://dest.example.test/bot", 302, true, false, null, null,
                    new LinkResolverQueryPolicy("None", [], new Dictionary<string, string>(), null),
                    AccessPolicy: new LinkResolverAccessPolicy(BlockBots: true)),
                new(MobileOnlyId, DomainId, TenantId, "mobile-only", "https://dest.example.test/mobile", 302, true, false, null, null,
                    new LinkResolverQueryPolicy("None", [], new Dictionary<string, string>(), null),
                    AccessPolicy: new LinkResolverAccessPolicy(AllowedDevices: ["Mobile"])),
                new(GeoId, DomainId, TenantId, "geo-link", "https://dest.example.test/geo", 302, true, false, null, null,
                    new LinkResolverQueryPolicy("None", [], new Dictionary<string, string>(), null),
                    AccessPolicy: new LinkResolverAccessPolicy(AllowedCountries: ["IR"])),
                new(DistId, DomainId, TenantId, "dist", "https://dest.example.test/dist", 302, true, false, null, null,
                    new LinkResolverQueryPolicy("None", [], new Dictionary<string, string>(), null),
                    RateLimitPerMinute: 2, RateLimitDistributed: true, RateLimitFailOpen: false),
                new(DistOpenId, DomainId, TenantId, "dist-open", "https://dest.example.test/dist-open", 302, true, false, null, null,
                    new LinkResolverQueryPolicy("None", [], new Dictionary<string, string>(), null),
                    RateLimitPerMinute: 2, RateLimitDistributed: true, RateLimitFailOpen: true),
                new(ExhaustedId, DomainId, TenantId, "exhausted", "https://dest.example.test/exhausted", 302, true, false, null, null,
                    new LinkResolverQueryPolicy("None", [], new Dictionary<string, string>(), null),
                    UsageLimit: 1, UsedCount: 1),
                new(MultiToggleId, DomainId, TenantId, "multi-toggle", "https://dest.example.test/multi-toggle", 302, multiEnabled, false, null, null,
                    new LinkResolverQueryPolicy("None", [], new Dictionary<string, string>(), null)),
                new(MultiQuarantineId, DomainId, TenantId, "multi-quarantine", "https://dest.example.test/multi-quarantine", 302, true, false, null, null,
                    new LinkResolverQueryPolicy("None", [], new Dictionary<string, string>(), null)),
            };
            if (!includeQuarantined)
                links.RemoveAll(l => l.Id == MultiQuarantineId);
            var document = new LinkResolverDocument(
                EnvId,
                [new LinkResolverDomain(DomainId, "go.example.test", TenantId, true, true, 410, 600, 302)],
                links,
                new LinkResolverSettings(["api", "health"]));
            var envelope = LinkSnapshotSerializer.CreateEnvelope(3, LinkSnapshotSerializer.CurrentSchemaVersion, document, DateTime.UtcNow);
            File.WriteAllText(_linksFile, LinkSnapshotSerializer.Serialize(envelope));
        }

        public async Task ConsumeAsync(string csrf, Guid linkId, string userAgent, HttpStatusCode expected)
        {
            using var response = await PostFormAsync(Client, "once", new Dictionary<string, string>
            {
                ["__csrf"] = csrf, ["action"] = "confirm",
            }, userAgent);
            Assert.Equal(expected, response.StatusCode);
        }

        public void Dispose()
        {
            Client.Dispose();
            Factory.Dispose();
            if (File.Exists(_linksFile)) File.Delete(_linksFile);
        }
    }

    private sealed class ProxyFactory : WebApplicationFactory<Program>
    {
        private readonly string _linksFile;
        private readonly FakeProtectionClient _protection;
        private readonly FakeDistributedLimiter _distributed;
        private readonly bool _allowFailOpen;

        public ProxyFactory(string linksFile, FakeProtectionClient protection, FakeDistributedLimiter distributed, bool allowFailOpen)
        {
            _linksFile = linksFile;
            _protection = protection;
            _distributed = distributed;
            _allowFailOpen = allowFailOpen;
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Tara:Link:ResolverEnabled"] = "true",
                    ["Tara:Link:LinksFilePath"] = _linksFile,
                    ["Tara:Link:Analytics:Enabled"] = "false",
                    ["Tara:Link:RateLimit:Enabled"] = "false",
                    ["Tara:Link:RateLimit:DistributedEnabled"] = "true",
                    ["Tara:Link:RateLimit:AllowFailOpen"] = _allowFailOpen ? "true" : "false",
                    ["Tara:Link:Security:GrantSigningKey"] = "test-only-grant-signing-key-1234567890",
                    ["Tara:Link:Security:PasswordVerifyPerMinute"] = "3",
                    ["Tara:Node:Enabled"] = "false",
                    ["Tara:Link:GeoIp:Enabled"] = "false",
                });
            });
            builder.ConfigureTestServices(services =>
            {
                var existingProtection = services.SingleOrDefault(d => d.ServiceType == typeof(ILinkProtectionClient));
                if (existingProtection is not null) services.Remove(existingProtection);
                services.AddSingleton<ILinkProtectionClient>(_protection);
                var existingDistributed = services.SingleOrDefault(d => d.ServiceType == typeof(ILinkDistributedRateLimiter));
                if (existingDistributed is not null) services.Remove(existingDistributed);
                services.AddSingleton<ILinkDistributedRateLimiter>(_distributed);
            });
        }
    }

    private sealed class FakeProtectionClient : ILinkProtectionClient
    {
        public List<string> PasswordCalls { get; } = [];
        public List<string> UsageCalls { get; } = [];
        public bool ReturnNullForUsage { get; set; }
        public bool ReturnNullAfterCommit { get; set; }
        private readonly Dictionary<string, int> _usageByKey = new(StringComparer.Ordinal);
        private int _used;
        public int SuccessfulConsumptions { get; private set; }

        public Task<LinkPasswordVerifyResponse?> VerifyPasswordAsync(
            Guid environmentId, Guid linkId, string password, string? clientKey, CancellationToken cancellationToken)
        {
            PasswordCalls.Add(linkId.ToString("N"));
            if (linkId != LockedId || environmentId != EnvId)
                return Task.FromResult<LinkPasswordVerifyResponse?>(new LinkPasswordVerifyResponse(false, "not_found"));
            return Task.FromResult<LinkPasswordVerifyResponse?>(
                new LinkPasswordVerifyResponse(password == Password, password == Password ? null : "invalid_password"));
        }

        public Task<LinkUsageConsumeResponse?> ConsumeUsageAsync(
            Guid environmentId, Guid linkId, string consumptionKey, CancellationToken cancellationToken)
        {
            UsageCalls.Add(consumptionKey);
            if (ReturnNullForUsage) return Task.FromResult<LinkUsageConsumeResponse?>(null);
            if (environmentId != EnvId || linkId != OnceId)
                return Task.FromResult<LinkUsageConsumeResponse?>(new LinkUsageConsumeResponse(false, "not_found", 0, null));
            if (_usageByKey.ContainsKey(consumptionKey))
                return Task.FromResult<LinkUsageConsumeResponse?>(new LinkUsageConsumeResponse(true, "consumed", _used, Math.Max(0, 1 - _used)));
            if (_used >= 1)
                return Task.FromResult<LinkUsageConsumeResponse?>(new LinkUsageConsumeResponse(false, "limit_reached", _used, 0));
            _used++;
            _usageByKey[consumptionKey] = 1;
            SuccessfulConsumptions++;
            if (ReturnNullAfterCommit)
                return Task.FromResult<LinkUsageConsumeResponse?>(null);
            return Task.FromResult<LinkUsageConsumeResponse?>(new LinkUsageConsumeResponse(true, "consumed", _used, 0));
        }
    }

    private sealed class FakeDistributedLimiter : ILinkDistributedRateLimiter
    {
        public bool IsEnabled => true;
        public bool Allowed { get; set; } = true;
        public bool Unavailable { get; set; }
        public int Calls { get; private set; }
        public string LastKey { get; private set; } = string.Empty;

        public Task<LinkDistributedRateLimitDecision> TryAcquireAsync(
            string key, int limitPerMinute, bool failOpen, CancellationToken cancellationToken)
        {
            Calls++;
            LastKey = key;
            if (Unavailable)
                return Task.FromResult(new LinkDistributedRateLimitDecision(failOpen, 60, Unavailable: true));
            return Task.FromResult(new LinkDistributedRateLimitDecision(Allowed, 60));
        }
    }
}
