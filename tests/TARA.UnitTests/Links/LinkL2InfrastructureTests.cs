using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using TARA.Common.Links;
using TARA.Contracts.Links;
using TARA.Management.API.Links;
using TARA.Persistence;
using TARA.Persistence.Links;

namespace TARA.UnitTests.Links;

public sealed class LinkL2InfrastructureTests : IClassFixture<LinkApiFactory>
{
    private readonly LinkApiFactory _factory;
    public LinkL2InfrastructureTests(LinkApiFactory factory) => _factory = factory;

    [Fact]
    public async Task Cache_is_optional_scope_isolated_invalidated_and_falls_back_on_redis_outage()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Tara:Link:Cache:Enabled"] = "true",
            ["Tara:Link:Cache:Provider"] = "Memory",
        }).Build();
        var metrics = new LinkCacheMetrics();
        await using var cache = new LinkCacheService(config, NullLogger<LinkCacheService>.Instance, metrics);
        var env = Guid.NewGuid();
        var calls = 0;
        Task<int> Factory(CancellationToken _) => Task.FromResult(++calls);

        Assert.Equal(1, await cache.GetOrCreateAsync(env, "scope-a", "key", Factory));
        Assert.Equal(1, await cache.GetOrCreateAsync(env, "scope-a", "key", Factory));
        Assert.Equal(1, metrics.Hits);
        Assert.Equal(1, metrics.Misses);

        Assert.Equal(2, await cache.GetOrCreateAsync(env, "scope-b", "key", Factory));
        await cache.InvalidateEnvironmentAsync(env);
        Assert.Equal(3, await cache.GetOrCreateAsync(env, "scope-a", "key", Factory));
        Assert.Equal(1, metrics.Invalidations);

        var disabledConfig = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Tara:Link:Cache:Enabled"] = "false",
        }).Build();
        await using var disabled = new LinkCacheService(disabledConfig, NullLogger<LinkCacheService>.Instance, new LinkCacheMetrics());
        var disabledCalls = 0;
        Task<int> DisabledFactory(CancellationToken _) => Task.FromResult(++disabledCalls);
        await disabled.GetOrCreateAsync(env, "s", "k", DisabledFactory);
        await disabled.GetOrCreateAsync(env, "s", "k", DisabledFactory);
        Assert.Equal(2, disabledCalls);

        var redisConfig = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Tara:Link:Cache:Enabled"] = "true",
            ["Tara:Link:Cache:Provider"] = "Redis",
            ["Tara:Link:Cache:RedisConnectionString"] = "127.0.0.1:1,abortConnect=false,connectTimeout=100,syncTimeout=100",
        }).Build();
        var redisMetrics = new LinkCacheMetrics();
        await using var redisCache = new LinkCacheService(redisConfig, NullLogger<LinkCacheService>.Instance, redisMetrics);
        var fallbackCalls = 0;
        Task<int> FallbackFactory(CancellationToken _) => Task.FromResult(++fallbackCalls);
        Assert.Equal(1, await redisCache.GetOrCreateAsync(env, "s", "k", FallbackFactory));
        Assert.True(redisMetrics.Errors >= 1);
    }

    [Fact]
    public void Management_forwarded_headers_policy_is_independent_opt_in_and_fail_closed()
    {
        var unrelatedOnly = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Tara:ForwardedHeaders:Enabled"] = "true",
            ["Tara:ForwardedHeaders:KnownProxies:0"] = "10.0.0.1",
        }).Build();
        var policyDisabled = new TARA.Runtime.Configuration.TaraForwardedHeadersPolicy(
            unrelatedOnly, NullLogger<TARA.Runtime.Configuration.TaraForwardedHeadersPolicy>.Instance,
            "Tara:Management:ForwardedHeaders");
        Assert.False(policyDisabled.Enabled);
        Assert.False(policyDisabled.IsTrustedProxy(IPAddress.Parse("10.0.0.1")));

        var noTrusted = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Tara:Management:ForwardedHeaders:Enabled"] = "true",
        }).Build();
        var policyNoTrusted = new TARA.Runtime.Configuration.TaraForwardedHeadersPolicy(
            noTrusted, NullLogger<TARA.Runtime.Configuration.TaraForwardedHeadersPolicy>.Instance,
            "Tara:Management:ForwardedHeaders");
        Assert.False(policyNoTrusted.Enabled);
        Assert.NotEmpty(policyNoTrusted.Warnings);

        var configured = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Tara:Management:ForwardedHeaders:Enabled"] = "true",
            ["Tara:Management:ForwardedHeaders:KnownProxies:0"] = "10.0.0.1",
            ["Tara:Management:ForwardedHeaders:KnownNetworks:0"] = "10.20.0.0/16",
            ["Tara:Management:ForwardedHeaders:KnownNetworks:1"] = "not-a-network",
            ["Tara:Management:ForwardedHeaders:ForwardLimit"] = "2",
        }).Build();
        var policy = new TARA.Runtime.Configuration.TaraForwardedHeadersPolicy(
            configured, NullLogger<TARA.Runtime.Configuration.TaraForwardedHeadersPolicy>.Instance,
            "Tara:Management:ForwardedHeaders");
        Assert.True(policy.Enabled);
        Assert.True(policy.IsTrustedProxy(IPAddress.Parse("10.0.0.1")));
        Assert.True(policy.IsTrustedProxy(IPAddress.Parse("10.20.5.6")));
        Assert.False(policy.IsTrustedProxy(IPAddress.Parse("10.21.5.6")));
        Assert.Equal(2, policy.ForwardLimit);
        Assert.Contains(policy.Warnings, w => w.Contains("not-a-network"));
        Assert.True(policy.CreateForwardedHeaders().HasFlag(Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedFor));
    }

    [Fact]
    public void Cidr_user_agent_classifier_and_geoip_are_deterministic_and_fail_safe()
    {
        Assert.True(LinkCidrMatcher.TryParse("10.1.0.0/16", out var v4));
        Assert.True(v4!.Contains(IPAddress.Parse("10.1.200.5")));
        Assert.False(v4.Contains(IPAddress.Parse("10.2.0.1")));
        Assert.True(LinkCidrMatcher.TryParse("2001:db8::/32", out var v6));
        Assert.True(v6!.Contains(IPAddress.Parse("2001:db8:1::5")));
        Assert.False(LinkCidrMatcher.TryParse("10.0.0.0/99", out _));
        Assert.False(LinkCidrMatcher.TryParse("not-an-ip", out _));

        var chrome = LinkUserAgentClassifier.Classify("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 Chrome/120.0 Safari/537.36");
        Assert.False(chrome.IsBot);
        Assert.Equal("Desktop", chrome.DeviceType);
        Assert.Equal("Chrome", chrome.Browser);
        Assert.Equal("Windows", chrome.OperatingSystem);
        var iphone = LinkUserAgentClassifier.Classify("Mozilla/5.0 (iPhone; CPU iPhone OS 17_0 like Mac OS X) AppleWebKit/605.1.15 Version/17.0 Mobile/15E148 Safari/604.1");
        Assert.Equal("Mobile", iphone.DeviceType);
        Assert.Equal("iOS", iphone.OperatingSystem);
        var bot = LinkUserAgentClassifier.Classify("Mozilla/5.0 (compatible; Googlebot/2.1; +http://www.google.com/bot.html)");
        Assert.True(bot.IsBot);
        Assert.Equal("Bot", bot.DeviceType);

        var path = Path.Combine(Path.GetTempPath(), $"tara-geo-{Guid.NewGuid():N}.csv");
        File.WriteAllText(path, "# test geo\n10.0.0.0/8,IR\n2001:db8::/32,US\ninvalid,XX\n");
        try
        {
            var options = Options.Create(new TARA.LinkResolver.LinkResolverOptions
            {
                GeoIp = new TARA.LinkResolver.LinkGeoIpOptions { Enabled = true, DatabasePath = path },
            });
            var resolver = new TARA.LinkResolver.LinkGeoIpResolver(options);
            Assert.True(resolver.Available);
            Assert.Equal("IR", resolver.ResolveCountry(IPAddress.Parse("10.1.2.3")));
            Assert.Equal("US", resolver.ResolveCountry(IPAddress.Parse("2001:db8::1")));
            Assert.Null(resolver.ResolveCountry(IPAddress.Parse("8.8.8.8")));
        }
        finally
        {
            File.Delete(path);
        }

        var missing = new TARA.LinkResolver.LinkGeoIpResolver(Options.Create(new TARA.LinkResolver.LinkResolverOptions
        {
            GeoIp = new TARA.LinkResolver.LinkGeoIpOptions { Enabled = true, DatabasePath = path + ".missing" },
        }));
        Assert.False(missing.Available);
        Assert.Null(missing.ResolveCountry(IPAddress.Parse("10.1.2.3")));
    }

    [Fact]
    public void Snapshot_canonical_contract_omits_default_l2_fields_for_backward_compatibility()
    {
        var envId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var domainId = Guid.NewGuid();
        var linkId = Guid.NewGuid();
        var legacy = new LinkResolverDocument(envId,
            [new LinkResolverDomain(domainId, "go.example.test", tenantId, true, true, 410, 600, 302)],
            [new LinkResolverLink(linkId, domainId, tenantId, "legacy", "https://dest.example.test", 302, true, false, null, null,
                new LinkResolverQueryPolicy("None", [], new Dictionary<string, string>(), null))],
            new LinkResolverSettings(["api"]));
        var legacyJson = LinkSnapshotSerializer.Serialize(
            LinkSnapshotSerializer.CreateEnvelope(1, LinkSnapshotSerializer.CurrentSchemaVersion, legacy, DateTime.UtcNow));
        Assert.DoesNotContain("hasPassword", legacyJson, StringComparison.Ordinal);
        Assert.DoesNotContain("usageLimit", legacyJson, StringComparison.Ordinal);
        Assert.True(LinkSnapshotSerializer.TryDeserializeAndVerify(legacyJson, out _, out var reason), reason);

        var protectedLink = legacy with
        {
            Links = [legacy.Links[0] with { HasPassword = true, PasswordUpdatedTicks = 123, UsageLimit = 1, UsedCount = 0 }],
        };
        var protectedJson = LinkSnapshotSerializer.Serialize(
            LinkSnapshotSerializer.CreateEnvelope(2, LinkSnapshotSerializer.CurrentSchemaVersion, protectedLink, DateTime.UtcNow));
        Assert.Contains("hasPassword", protectedJson, StringComparison.Ordinal);
        Assert.DoesNotContain("passwordHash", protectedJson, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Rabbit_pipeline_publish_retry_bounded_queue_fallback_deadletter_and_consumer_retry()
    {
        var client = _factory.CreateClient();
        var admin = await LinkL2TestHelpers.LoginAsync(client, "admin@tara.local", "Admin123!");
        var envId = await LinkL2TestHelpers.CreateEnvironmentAsync(client, admin);
        var domain = await LinkL2TestHelpers.CreateVerifiedDomainAsync(client, admin, envId, $"mq-{Guid.NewGuid():N}.example.test");
        var link = await LinkL2TestHelpers.CreateLinkAsync(client, admin, envId, domain.Id, "mq-link", "https://dest.example.test/mq");
        var scopeFactory = _factory.Services.GetRequiredService<IServiceScopeFactory>();

        var broker = new FakeBroker { PublishResult = true };
        var metrics = new LinkAnalyticsPipelineMetrics();
        var options = Options.Create(new LinkAnalyticsRabbitMqOptions
        {
            Enabled = true,
            MaxRetries = 2,
            RetryBackoffMs = 10,
            FallbackToLocal = true,
            QueueCapacity = 10,
        });
        var pipeline = new LinkAnalyticsPipeline(options, broker, metrics, scopeFactory, NullLogger<LinkAnalyticsPipeline>.Instance);

        var request = new LinkAnalyticsIngestRequest("node", new[]
        {
            new LinkClickEventDto(Guid.NewGuid(), envId, link.TenantId, link.Id, domain.Id, DateTime.UtcNow, "Redirected", 302, 5,
                "v1", "ref.example", false, null, "Desktop", "Chrome", "Windows", "IR"),
        });
        await pipeline.PublishWithRetryAsync(request, CancellationToken.None);
        Assert.Equal(1, metrics.Published);
        Assert.Equal(1, broker.Published.Count);

        // Publish fails: retries then falls back to local SQL ingestion and records a dead letter.
        broker.PublishResult = false;
        var scopeFactoryForCheck = scopeFactory;
        await pipeline.PublishWithRetryAsync(request with
        {
            Events = [request.Events![0] with { EventId = Guid.NewGuid() }],
        }, CancellationToken.None);
        Assert.Equal(1, metrics.PublishFailed);
        Assert.Equal(1, metrics.FallbackLocal);
        await using (var scope = scopeFactoryForCheck.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<TaraDbContext>();
            Assert.Equal(1, await db.LinkAnalyticsDeadLetters.CountAsync(d => d.Reason.Contains("fallback")));
            Assert.Equal(1, await db.LinkClickEvents.CountAsync(e => e.EnvironmentId == envId));
        }

        // Fallback disabled: dead-letter metric and broker DLQ.
        var noFallbackOptions = Options.Create(new LinkAnalyticsRabbitMqOptions
        {
            Enabled = true, MaxRetries = 1, RetryBackoffMs = 10, FallbackToLocal = false, QueueCapacity = 10,
        });
        var noFallbackMetrics = new LinkAnalyticsPipelineMetrics();
        var noFallbackPipeline = new LinkAnalyticsPipeline(noFallbackOptions, broker, noFallbackMetrics, scopeFactory, NullLogger<LinkAnalyticsPipeline>.Instance);
        await noFallbackPipeline.PublishWithRetryAsync(request, CancellationToken.None);
        Assert.Equal(1, noFallbackMetrics.DeadLettered);
        Assert.Equal(1, broker.DeadLettered.Count);

        // Bounded queue rejects overflow with dropped metric.
        var boundedBroker = new FakeBroker { PublishResult = true };
        var boundedMetrics = new LinkAnalyticsPipelineMetrics();
        var boundedPipeline = new LinkAnalyticsPipeline(options, boundedBroker, boundedMetrics, scopeFactory, NullLogger<LinkAnalyticsPipeline>.Instance);
        // New pipeline uses a fresh queue of capacity 10; full it without processing.
        var overflow = false;
        for (var i = 0; i < 12; i++)
        {
            var accepted = boundedPipeline.TryEnqueue(request, out _);
            if (!accepted) overflow = true;
        }
        Assert.True(overflow);
        Assert.True(boundedMetrics.QueueDropped >= 1);
        Assert.True(boundedMetrics.EventLoss >= 1);

        // Consumer success then retry/dead-letter on invalid payload.
        var consumeBroker = new FakeBroker { PublishResult = true };
        var consumeMetrics = new LinkAnalyticsPipelineMetrics();
        var consumePipeline = new LinkAnalyticsPipeline(options, consumeBroker, consumeMetrics, scopeFactory, NullLogger<LinkAnalyticsPipeline>.Instance);
        var consumeRequest = request with { Events = [request.Events![0] with { EventId = Guid.NewGuid() }] };
        var payloadOk = System.Text.Json.JsonSerializer.Serialize(consumeRequest, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web));
        await consumePipeline.ProcessConsumedAsync(new LinkAnalyticsBrokerMessage("m1", payloadOk, 0), CancellationToken.None);
        Assert.Equal(1, consumeMetrics.Consumed);
        Assert.Single(consumeBroker.Acked);

        await consumePipeline.ProcessConsumedAsync(new LinkAnalyticsBrokerMessage("bad", "{not-json", 0), CancellationToken.None);
        Assert.Equal(1, consumeMetrics.DeadLettered);
        Assert.Contains(consumeBroker.DeadLettered, d => d.MessageId == "bad");

        // Consume failure below max retries -> retried.
        var tooMany = new LinkAnalyticsIngestRequest("node", Enumerable.Range(0, 1001).Select(_ =>
            new LinkClickEventDto(Guid.NewGuid(), envId, link.TenantId, link.Id, domain.Id, DateTime.UtcNow, "Redirected", 302, 1, null, null, false)).ToList());
        var payloadTooMany = System.Text.Json.JsonSerializer.Serialize(tooMany, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web));
        await consumePipeline.ProcessConsumedAsync(new LinkAnalyticsBrokerMessage("retry-me", payloadTooMany, 0), CancellationToken.None);
        Assert.Equal(1, consumeMetrics.ConsumerRetried);
        Assert.Contains(consumeBroker.Retried, r => r.MessageId == "retry-me");
        await consumePipeline.ProcessConsumedAsync(new LinkAnalyticsBrokerMessage("dlq-me", payloadTooMany, 99), CancellationToken.None);
        Assert.Contains(consumeBroker.DeadLettered, d => d.MessageId == "dlq-me");
    }

    private sealed class FakeBroker : ILinkAnalyticsBroker
    {
        public bool IsEnabled => true;
        public bool PublishResult { get; set; }
        public List<string> Published { get; } = [];
        public List<string> Acked { get; } = [];
        public List<LinkAnalyticsBrokerMessage> Retried { get; } = [];
        public List<LinkAnalyticsBrokerMessage> DeadLettered { get; } = [];
        private readonly Queue<LinkAnalyticsBrokerMessage> _incoming = new();

        public Task<bool> PublishAsync(string messageId, string payload, CancellationToken cancellationToken)
        {
            if (PublishResult) Published.Add(messageId);
            return Task.FromResult(PublishResult);
        }

        public Task<LinkAnalyticsBrokerMessage?> TryReceiveAsync(CancellationToken cancellationToken) =>
            Task.FromResult(_incoming.TryDequeue(out var message) ? message : null);

        public Task AckAsync(LinkAnalyticsBrokerMessage message, CancellationToken cancellationToken)
        {
            Acked.Add(message.MessageId);
            return Task.CompletedTask;
        }

        public Task RetryAsync(LinkAnalyticsBrokerMessage message, CancellationToken cancellationToken)
        {
            Retried.Add(message);
            return Task.CompletedTask;
        }

        public Task DeadLetterAsync(LinkAnalyticsBrokerMessage message, string reason, CancellationToken cancellationToken)
        {
            DeadLettered.Add(message);
            return Task.CompletedTask;
        }
    }
}
