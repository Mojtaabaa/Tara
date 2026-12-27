using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using TARA.Contracts.Links;

namespace TARA.Tests.ProxyIntegration.Links;

public sealed class LinkResolverProxyTests : IDisposable
{
    private readonly string _linksFile;
    private readonly ProxyFactory _factory;
    private readonly HttpClient _client;

    public LinkResolverProxyTests()
    {
        _linksFile = Path.Combine(Path.GetTempPath(), $"tara-links-{Guid.NewGuid():N}.json");
        WriteSnapshot();
        _factory = new ProxyFactory(_linksFile);
        _client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("http://127.0.0.1"),
        });
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
        if (File.Exists(_linksFile)) File.Delete(_linksFile);
    }

    [Fact]
    public async Task Resolver_redirects_valid_link_and_applies_query_policy()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get,
            "http://go.example.test/training?ref=tests&utm_source=attacker&ignored=1");
        request.Headers.Host = "go.example.test";
        using var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        var location = response.Headers.Location!.ToString();
        Assert.StartsWith("https://dest.example.test/register?course=42", location, StringComparison.Ordinal);
        Assert.Contains("ref=tests", location, StringComparison.Ordinal);
        Assert.Contains("utm_source=tara", location, StringComparison.Ordinal);
        Assert.DoesNotContain("attacker", location, StringComparison.Ordinal);
        Assert.DoesNotContain("ignored", location, StringComparison.Ordinal);
        Assert.Contains("no-store", response.Headers.CacheControl?.ToString(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Resolver_head_returns_status_without_body_or_body_write()
    {
        using var request = new HttpRequestMessage(HttpMethod.Head, "http://go.example.test/training");
        request.Headers.Host = "go.example.test";
        using var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Found, response.StatusCode);
        Assert.Equal("https://dest.example.test/register?course=42&utm_source=tara", response.Headers.Location!.ToString());
    }

    [Fact]
    public async Task Resolver_handles_missing_disabled_expired_and_wrong_method()
    {
        using (var missing = await SendAsync(HttpMethod.Get, "go.example.test", "/missing-slug"))
            Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);

        using (var disabled = await SendAsync(HttpMethod.Get, "go.example.test", "/disabled-slug"))
            Assert.Equal(HttpStatusCode.Gone, disabled.StatusCode);

        using (var expired = await SendAsync(HttpMethod.Get, "go.example.test", "/expired-slug"))
            Assert.Equal(HttpStatusCode.Gone, expired.StatusCode);

        using (var wrongMethod = await SendAsync(HttpMethod.Post, "go.example.test", "/training"))
            Assert.Equal(HttpStatusCode.MethodNotAllowed, wrongMethod.StatusCode);

        using (var multiSegment = await SendAsync(HttpMethod.Get, "go.example.test", "/training/extra"))
            Assert.Equal(HttpStatusCode.NotFound, multiSegment.StatusCode);

        using (var reserved = await SendAsync(HttpMethod.Get, "go.example.test", "/health/live"))
            Assert.Equal(HttpStatusCode.OK, reserved.StatusCode);
    }

    [Fact]
    public async Task Resolver_does_not_intercept_unknown_host_or_reserved_paths()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "http://other.example.test/training");
        request.Headers.Host = "other.example.test";
        using var response = await _client.SendAsync(request);

        // No YARP route is configured for this host; request falls through existing pipeline (not a link redirect).
        Assert.NotEqual(HttpStatusCode.Found, response.StatusCode);
        Assert.Null(response.Headers.Location);
    }

    [Fact]
    public async Task Resolver_ignores_spoofed_forwarded_host_headers()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "http://other.example.test/training");
        request.Headers.Host = "other.example.test";
        request.Headers.TryAddWithoutValidation("X-Forwarded-Host", "go.example.test");
        request.Headers.TryAddWithoutValidation("Forwarded", "host=go.example.test;proto=http");
        request.Headers.TryAddWithoutValidation("X-Original-Host", "go.example.test");
        using var response = await _client.SendAsync(request);

        Assert.NotEqual(HttpStatusCode.Found, response.StatusCode);
        Assert.Null(response.Headers.Location);
    }

    [Fact]
    public async Task Resolver_accepts_persian_error_page_based_on_accept_language()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "http://go.example.test/missing");
        request.Headers.Host = "go.example.test";
        request.Headers.TryAddWithoutValidation("Accept-Language", "fa-IR,fa;q=0.9");
        using var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("dir=\"rtl\"", body, StringComparison.Ordinal);
        Assert.Contains("تارا", body, StringComparison.Ordinal);
        Assert.DoesNotContain("Exception", body, StringComparison.OrdinalIgnoreCase);
    }

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string host, string path)
    {
        var request = new HttpRequestMessage(method, $"http://{host}{path}");
        request.Headers.Host = host;
        return await _client.SendAsync(request);
    }

    private void WriteSnapshot()
    {
        var envId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        var tenantId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        var domainId = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
        var document = new LinkResolverDocument(
            envId,
            [new LinkResolverDomain(domainId, "go.example.test", tenantId, true, true, 410, 600, 302)],
            [
                new LinkResolverLink(
                    Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddd01"), domainId, tenantId, "training",
                    "https://dest.example.test/register?course=42", 302, true, false, null, null,
                    new LinkResolverQueryPolicy(
                        "AllowList",
                        ["ref"],
                        new Dictionary<string, string> { ["utm_source"] = "tara" },
                        null)),
                new LinkResolverLink(
                    Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddd02"), domainId, tenantId, "disabled-slug",
                    "https://dest.example.test/disabled", 302, false, false, null, null,
                    new LinkResolverQueryPolicy("None", [], new Dictionary<string, string>(), null)),
                new LinkResolverLink(
                    Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddd03"), domainId, tenantId, "expired-slug",
                    "https://dest.example.test/expired", 302, true, false, null, DateTime.UtcNow.AddMinutes(-5),
                    new LinkResolverQueryPolicy("None", [], new Dictionary<string, string>(), null)),
            ],
            new LinkResolverSettings(["api", "health"]));
        var envelope = LinkSnapshotSerializer.CreateEnvelope(3, LinkSnapshotSerializer.CurrentSchemaVersion, document, DateTime.UtcNow);
        File.WriteAllText(_linksFile, LinkSnapshotSerializer.Serialize(envelope));
    }

    private sealed class ProxyFactory(string linksFile) : WebApplicationFactory<Program>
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
                });
            });
        }
    }
}
