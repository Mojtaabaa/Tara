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

public sealed class LinkL3ResolverProxyTests
{
    private static readonly Guid EnvId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid TenantId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
    private static readonly Guid DomainId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
    private static readonly Guid RuleLinkId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddd01");
    private static readonly Guid StableLinkId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddd02");
    private static readonly Guid ExperimentLinkId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddd03");
    private static readonly Guid FailoverLinkId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddd04");
    private static readonly Guid FallbackLinkId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddd05");
    private static readonly Guid DeadLinkId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddd06");
    private static readonly Guid AccessLinkId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddd07");
    private static readonly Guid UsageLinkId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddd08");

    private const string MobileUa = "Mozilla/5.0 (Linux; Android 14) Chrome/120 Mobile Safari/537.36";
    private const string DesktopUa = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) Chrome/120 Safari/537.36";

    private static LinkResolverDestination Dest(Guid? id, string name, string url, int priority, int weight = 100,
        bool enabled = true, bool fallback = false, bool hasHealth = false, LinkResolverDestinationHealth? health = null) =>
        new(id ?? GuidFrom(name), name, url, priority, weight, enabled, false, fallback, !fallback, null, null, hasHealth, health);

    private static Guid GuidFrom(string name) => new(System.Security.Cryptography.MD5.HashData(System.Text.Encoding.UTF8.GetBytes(name)));

    private static LinkResolverLink Link(Guid id, string slug, string fallbackUrl, LinkResolverDestination[] destinations,
        LinkResolverRoutingPolicy policy, LinkResolverAccessPolicy? accessPolicy = null, int usageLimit = 0,
        bool hasPassword = false, Guid[]? reserved = null) =>
        new(id, DomainId, TenantId, slug, fallbackUrl, 302, true, false, null, null,
            new LinkResolverQueryPolicy("None", [], new Dictionary<string, string>(), null),
            AccessPolicy: accessPolicy,
            UsageLimit: usageLimit,
            HasPassword: hasPassword,
            Destinations: destinations,
            RoutingPolicy: policy);

    private sealed class Harness : IDisposable
    {
        private readonly string _linksFile;
        public HttpClient Client { get; }
        public FakeProtectionClient Protection { get; } = new();
        private readonly ProxyFactory _factory;

        public Harness()
        {
            _linksFile = Path.Combine(Path.GetTempPath(), $"tara-l3-links-{Guid.NewGuid():N}.json");
            WriteSnapshot();
            _factory = new ProxyFactory(_linksFile, Protection);
            Client = _factory.CreateClient(new WebApplicationFactoryClientOptions
            {
                AllowAutoRedirect = false,
                BaseAddress = new Uri("http://127.0.0.1"),
            });
        }

        private void WriteSnapshot()
        {
            var links = new List<LinkResolverLink>();

            // 1. Rule + priority + header allowlist + query/device.
            var eu = Dest(null, "eu", "https://eu.example.test/landing", priority: 10);
            var us = Dest(null, "us", "https://us.example.test/landing", priority: 20);
            links.Add(Link(RuleLinkId, "rules", "https://eu.example.test/landing", [eu, us],
                new LinkResolverRoutingPolicy(LinkRoutingAlgorithms.Priority, false, false,
                    Rules:
                    [
                        new LinkResolverRoutingRule(Guid.NewGuid(), "VIP", 1, true, null, null,
                            new LinkRuleCondition
                            {
                                Type = "group", GroupOperator = "and", Children =
                                [
                                    new LinkRuleCondition { Type = "condition", Field = "header.x-tara-segment", Operator = "equals", Value = "vip" },
                                    new LinkRuleCondition { Type = "condition", Field = "device", Operator = "equals", Value = "Mobile" },
                                ],
                            }, us.Id),
                    ])));

            // 2. Stable weighted assignment.
            var a = Dest(null, "stable-a", "https://a.example.test/landing", priority: 1, weight: 50);
            var b = Dest(null, "stable-b", "https://b.example.test/landing", priority: 2, weight: 50);
            links.Add(Link(StableLinkId, "stable", a.TargetUrl, [a, b],
                new LinkResolverRoutingPolicy(LinkRoutingAlgorithms.StableVisitor, false, false)));

            // 3. Running experiment split.
            var control = Dest(null, "exp-control", "https://control.example.test/landing", priority: 1);
            var variant = Dest(null, "exp-variant", "https://variant.example.test/landing", priority: 2);
            var segment = Dest(null, "exp-segment-unused", "https://unused.example.test/landing", priority: 99);
            var experiment = new LinkResolverExperiment(Guid.NewGuid(), "Hero", "Running",
                DateTime.UtcNow.AddHours(-1), DateTime.UtcNow.AddHours(1), "Redirects", null, "salt-abc",
                [
                    new LinkResolverExperimentVariant(Guid.NewGuid(), "Control", control.Id, 50, true, true),
                    new LinkResolverExperimentVariant(Guid.NewGuid(), "Variant", variant.Id, 50, false, true),
                ]);
            links.Add(Link(ExperimentLinkId, "experiment", segment.TargetUrl, [control, variant, segment],
                new LinkResolverRoutingPolicy(LinkRoutingAlgorithms.Priority, false, false, Experiment: experiment)));

            // 4. Health failover (primary unhealthy, secondary healthy).
            var unhealthy = Dest(null, "health-primary", "https://sick.example.test/landing", priority: 1, hasHealth: true,
                health: new LinkResolverDestinationHealth("Unhealthy", DateTime.UtcNow, 120));
            var healthy = Dest(null, "health-secondary", "https://healthy.example.test/landing", priority: 2, hasHealth: true,
                health: new LinkResolverDestinationHealth("Healthy", DateTime.UtcNow, 120));
            links.Add(Link(FailoverLinkId, "failover", unhealthy.TargetUrl, [unhealthy, healthy],
                new LinkResolverRoutingPolicy(LinkRoutingAlgorithms.Priority, HealthAware: true, RequireHealthy: false)));

            // 5. Fallback destination used only when primaries are unhealthy.
            var n1 = Dest(null, "fallback-primary", "https://primary.example.test/landing", priority: 1, hasHealth: true,
                health: new LinkResolverDestinationHealth("Unhealthy", DateTime.UtcNow, 120));
            var fb = Dest(null, "fallback-dest", "https://fallback.example.test/landing", priority: 99, fallback: true, hasHealth: true,
                health: new LinkResolverDestinationHealth("Healthy", DateTime.UtcNow, 120));
            links.Add(Link(FallbackLinkId, "fallback", fb.TargetUrl, [n1, fb],
                new LinkResolverRoutingPolicy(LinkRoutingAlgorithms.Priority, HealthAware: true, RequireHealthy: false)));

            // 6. All unhealthy without fallback.
            var dead1 = Dest(null, "dead-1", "https://dead1.example.test/landing", priority: 1, hasHealth: true,
                health: new LinkResolverDestinationHealth("Unhealthy", DateTime.UtcNow, 120));
            var dead2 = Dest(null, "dead-2", "https://dead2.example.test/landing", priority: 2, hasHealth: true,
                health: new LinkResolverDestinationHealth("Disabled", DateTime.UtcNow, 120));
            links.Add(Link(DeadLinkId, "dead", dead1.TargetUrl, [dead1, dead2],
                new LinkResolverRoutingPolicy(LinkRoutingAlgorithms.Priority, HealthAware: true, RequireHealthy: false)));

            // 7. Access policy runs before routing.
            var accA = Dest(null, "access-a", "https://access-a.example.test/landing", priority: 1);
            var accB = Dest(null, "access-b", "https://access-b.example.test/landing", priority: 2);
            links.Add(Link(AccessLinkId, "guarded", accA.TargetUrl, [accA, accB],
                new LinkResolverRoutingPolicy(LinkRoutingAlgorithms.Priority, false, false),
                accessPolicy: new LinkResolverAccessPolicy(AllowedDevices: ["Mobile"])));

            // 8. Usage confirmation routes to selected destination.
            var usageA = Dest(null, "usage-a", "https://usage-a.example.test/landing", priority: 1);
            var usageB = Dest(null, "usage-b", "https://usage-b.example.test/landing", priority: 2);
            links.Add(Link(UsageLinkId, "usage", usageA.TargetUrl, [usageA, usageB],
                new LinkResolverRoutingPolicy(LinkRoutingAlgorithms.Priority, false, false,
                    Rules:
                    [
                        new LinkResolverRoutingRule(Guid.NewGuid(), "utm", 1, true, null, null,
                            new LinkRuleCondition
                            {
                                Type = "condition", Field = "utm_campaign", Operator = "equals", Value = "spring",
                            }, usageB.Id),
                    ]),
                usageLimit: 1));

            var document = new LinkResolverDocument(
                EnvId,
                [new LinkResolverDomain(DomainId, "go.example.test", TenantId, true, true, 410, 600, 302)],
                links,
                new LinkResolverSettings(["api", "health"], ["x-tara-segment"]));
            var envelope = LinkSnapshotSerializer.CreateEnvelope(3, LinkSnapshotSerializer.CurrentSchemaVersion, document, DateTime.UtcNow);
            File.WriteAllText(_linksFile, LinkSnapshotSerializer.Serialize(envelope));
        }

        public void Dispose()
        {
            Client.Dispose();
            _factory.Dispose();
            if (File.Exists(_linksFile)) File.Delete(_linksFile);
        }
    }

    private sealed class ProxyFactory(string linksFile, FakeProtectionClient protection) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Tara:Link:ResolverEnabled"] = "true",
                    ["Tara:Link:LinksFilePath"] = linksFile,
                    ["Tara:Link:Analytics:Enabled"] = "false",
                    ["Tara:Link:RateLimit:Enabled"] = "false",
                    ["Tara:Node:Enabled"] = "false",
                    ["Tara:Link:Routing:Enabled"] = "true",
                    ["Tara:Link:Routing:AllowedHeaders:0"] = "x-tara-segment",
                    ["Tara:Link:Security:GrantSigningKey"] = "test-only-grant-signing-key-1234567890",
                });
            });
            builder.ConfigureTestServices(services =>
            {
                var existing = services.SingleOrDefault(d => d.ServiceType == typeof(ILinkProtectionClient));
                if (existing is not null) services.Remove(existing);
                services.AddSingleton<ILinkProtectionClient>(protection);
            });
        }
    }

    private sealed class FakeProtectionClient : ILinkProtectionClient
    {
        public Task<LinkPasswordVerifyResponse?> VerifyPasswordAsync(Guid environmentId, Guid linkId, string password, string? clientKey, CancellationToken cancellationToken) =>
            Task.FromResult<LinkPasswordVerifyResponse?>(new LinkPasswordVerifyResponse(false, "invalid_password"));

        public Task<LinkUsageConsumeResponse?> ConsumeUsageAsync(Guid environmentId, Guid linkId, string consumptionKey, CancellationToken cancellationToken) =>
            Task.FromResult<LinkUsageConsumeResponse?>(new LinkUsageConsumeResponse(true, "consumed", 1, 0));
    }

    private static async Task<HttpResponseMessage> SendAsync(HttpClient client, string path, string userAgent,
        Dictionary<string, string>? headers = null, string? acceptLanguage = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"http://go.example.test/{path}");
        request.Headers.Host = "go.example.test";
        request.Headers.TryAddWithoutValidation("User-Agent", userAgent);
        if (acceptLanguage is not null)
            request.Headers.TryAddWithoutValidation("Accept-Language", acceptLanguage);
        if (headers is not null)
            foreach (var pair in headers)
                request.Headers.TryAddWithoutValidation(pair.Key, pair.Value);
        return await client.SendAsync(request);
    }

    [Fact]
    public async Task Rules_match_allowlisted_header_and_device_and_ignore_disallowed_headers()
    {
        using var harness = new Harness();
        // Mobile + vip header => rule to US.
        using (var vip = await SendAsync(harness.Client, "rules", MobileUa,
                   new Dictionary<string, string> { ["x-tara-segment"] = "vip" }))
        {
            Assert.Equal(HttpStatusCode.Found, vip.StatusCode);
            Assert.Equal("https://us.example.test/landing", vip.Headers.Location?.ToString());
        }
        // Header present but desktop => no match => priority EU.
        using (var desktop = await SendAsync(harness.Client, "rules", DesktopUa,
                   new Dictionary<string, string> { ["x-tara-segment"] = "vip" }))
        {
            Assert.Equal(HttpStatusCode.Found, desktop.StatusCode);
            Assert.Equal("https://eu.example.test/landing", desktop.Headers.Location?.ToString());
        }
        // Disallowed header cannot influence routing.
        using (var disallowed = await SendAsync(harness.Client, "rules", MobileUa,
                   new Dictionary<string, string> { ["x-secret"] = "vip" }))
        {
            Assert.Equal(HttpStatusCode.Found, disallowed.StatusCode);
            Assert.Equal("https://eu.example.test/landing", disallowed.Headers.Location?.ToString());
        }
    }

    [Fact]
    public async Task Stable_visitor_weighted_assignment_is_deterministic_across_requests_and_nodes()
    {
        using var harness = new Harness();
        string? firstLocation = null;
        for (var i = 0; i < 5; i++)
        {
            using var response = await SendAsync(harness.Client, "stable", MobileUa);
            Assert.Equal(HttpStatusCode.Found, response.StatusCode);
            var location = response.Headers.Location!.ToString();
            firstLocation ??= location;
            Assert.Equal(firstLocation, location);
        }

        var seen = new HashSet<string>(StringComparer.Ordinal);
        var variedAgents = new[]
        {
            "Mozilla/5.0 (Linux; Android 14) Chrome/120 Mobile Safari/537.36",
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) Chrome/120 Safari/537.36",
            "Mozilla/5.0 (iPhone; CPU iPhone OS 17_0 like Mac OS X) Version/17.0 Mobile/15E148 Safari/604.1",
            "Mozilla/5.0 (Macintosh; Intel Mac OS X 14_0) Version/17.0 Safari/605.1.15",
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) Edg/120.0",
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64; rv:121.0) Gecko/20100101 Firefox/121.0",
            "Mozilla/5.0 (X11; Ubuntu; Linux x86_64; rv:121.0) Gecko/20100101 Firefox/121.0",
            "Mozilla/5.0 (iPad; CPU OS 17_0 like Mac OS X) Version/17.0 Mobile/15E148 Safari/604.1",
            "Mozilla/5.0 (Linux; Android 14) Firefox/121.0 Mobile",
            "Mozilla/5.0 (Macintosh; Intel Mac OS X 14_0) Chrome/120 Safari/537.36",
        };
        for (var pass = 0; pass < 3; pass++)
        {
            foreach (var agent in variedAgents)
            {
                using var response = await SendAsync(harness.Client, "stable", agent);
                Assert.Equal(HttpStatusCode.Found, response.StatusCode);
                seen.Add(response.Headers.Location!.ToString());
            }
        }
        Assert.Equal(2, seen.Count);
        Assert.Contains("https://a.example.test/landing", seen);
        Assert.Contains("https://b.example.test/landing", seen);
    }

    [Fact]
    public async Task Experiment_splits_stably_and_never_uses_non_variant_destinations_while_running()
    {
        using var harness = new Harness();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        string? first = null;
        var variedAgents = new[]
        {
            "Mozilla/5.0 (Linux; Android 14) Chrome/120 Mobile Safari/537.36",
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) Chrome/120 Safari/537.36",
            "Mozilla/5.0 (iPhone; CPU iPhone OS 17_0 like Mac OS X) Version/17.0 Mobile/15E148 Safari/604.1",
            "Mozilla/5.0 (Macintosh; Intel Mac OS X 14_0) Version/17.0 Safari/605.1.15",
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) Edg/120.0",
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64; rv:121.0) Gecko/20100101 Firefox/121.0",
            "Mozilla/5.0 (X11; Ubuntu; Linux x86_64; rv:121.0) Gecko/20100101 Firefox/121.0",
            "Mozilla/5.0 (iPad; CPU OS 17_0 like Mac OS X) Version/17.0 Mobile/15E148 Safari/604.1",
            "Mozilla/5.0 (Linux; Android 14) Firefox/121.0 Mobile",
            "Mozilla/5.0 (Macintosh; Intel Mac OS X 14_0) Chrome/120 Safari/537.36",
        };
        for (var pass = 0; pass < 3; pass++)
        {
            foreach (var agent in variedAgents)
            {
                using var response = await SendAsync(harness.Client, "experiment", agent);
                Assert.Equal(HttpStatusCode.Found, response.StatusCode);
                var location = response.Headers.Location!.ToString();
                Assert.True(location is "https://control.example.test/landing" or "https://variant.example.test/landing", location);
                seen.Add(location);
                first ??= location;
                if (first is not null && pass == 0)
                {
                    using var again = await SendAsync(harness.Client, "experiment", agent);
                    Assert.Equal(location, again.Headers.Location?.ToString());
                }
            }
        }
        Assert.Equal(2, seen.Count);
    }

    [Fact]
    public async Task Health_aware_failover_uses_healthy_secondary_fallback_only_when_needed_and_fails_closed_503()
    {
        using var harness = new Harness();
        using (var failover = await SendAsync(harness.Client, "failover", MobileUa))
        {
            Assert.Equal(HttpStatusCode.Found, failover.StatusCode);
            Assert.Equal("https://healthy.example.test/landing", failover.Headers.Location?.ToString());
        }
        using (var fallback = await SendAsync(harness.Client, "fallback", MobileUa))
        {
            Assert.Equal(HttpStatusCode.Found, fallback.StatusCode);
            Assert.Equal("https://fallback.example.test/landing", fallback.Headers.Location?.ToString());
        }
        using (var dead = await SendAsync(harness.Client, "dead", MobileUa))
        {
            Assert.Equal(HttpStatusCode.ServiceUnavailable, dead.StatusCode);
            Assert.Null(dead.Headers.Location);
            var body = await dead.Content.ReadAsStringAsync();
            Assert.Contains("No destination", body, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("no-store", dead.Headers.CacheControl?.ToString(), StringComparison.OrdinalIgnoreCase);
        }
        using (var deadFa = await SendAsync(harness.Client, "dead", MobileUa, acceptLanguage: "fa-IR"))
        {
            Assert.Equal(HttpStatusCode.ServiceUnavailable, deadFa.StatusCode);
            var body = await deadFa.Content.ReadAsStringAsync();
            Assert.Contains("dir=\"rtl\"", body, StringComparison.Ordinal);
            Assert.Contains("مقصد", body, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task Access_policy_runs_before_routing_and_usage_confirmation_redirects_to_routed_destination()
    {
        using var harness = new Harness();
        using (var blocked = await SendAsync(harness.Client, "guarded", DesktopUa))
        {
            Assert.Equal(HttpStatusCode.Forbidden, blocked.StatusCode);
            Assert.Null(blocked.Headers.Location);
        }
        using (var allowed = await SendAsync(harness.Client, "guarded", MobileUa))
        {
            Assert.Equal(HttpStatusCode.Found, allowed.StatusCode);
            Assert.Equal("https://access-a.example.test/landing", allowed.Headers.Location?.ToString());
        }

        // Usage confirmation page then POST confirm should redirect to the rule-selected destination (usage-b).
        string csrf;
        using (var page = await SendAsync(harness.Client, "usage?utm_campaign=spring", MobileUa))
        {
            Assert.Equal(HttpStatusCode.OK, page.StatusCode);
            var html = await page.Content.ReadAsStringAsync();
            var match = Regex.Match(html, "name=\"__csrf\" value=\"([^\"]+)\"");
            Assert.True(match.Success, html);
            csrf = match.Groups[1].Value;
        }
        using var post = new HttpRequestMessage(HttpMethod.Post, "http://go.example.test/usage?utm_campaign=spring")
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__csrf"] = csrf,
                ["action"] = "confirm",
            }),
        };
        post.Headers.Host = "go.example.test";
        post.Headers.TryAddWithoutValidation("User-Agent", MobileUa);
        using var confirm = await harness.Client.SendAsync(post);
        if (confirm.StatusCode != HttpStatusCode.SeeOther)
        {
            var body = await confirm.Content.ReadAsStringAsync();
            Assert.Fail($"Expected 303, got {confirm.StatusCode}: {body}");
        }
        Assert.Equal("https://usage-b.example.test/landing", confirm.Headers.Location?.ToString());
    }
}
