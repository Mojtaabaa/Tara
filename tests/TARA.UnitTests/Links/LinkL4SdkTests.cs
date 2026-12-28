using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using TARA.Contracts.Links;
using TARA.Link.Client;

namespace TARA.UnitTests.Links;

public sealed class LinkL4SdkTests
{
    private sealed class StubHandler(Func<HttpRequestMessage, int, HttpResponseMessage> responder) : HttpMessageHandler
    {
        public int Calls { get; private set; }
        public List<HttpRequestMessage> Requests { get; } = [];
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            Requests.Add(request);
            return Task.FromResult(responder(request, Calls));
        }
    }

    private static HttpResponseMessage Json(object value, HttpStatusCode status = HttpStatusCode.OK) =>
        new(status) { Content = new StringContent(JsonSerializer.Serialize(value, new JsonSerializerOptions(JsonSerializerDefaults.Web)), Encoding.UTF8, "application/json") };

    [Fact]
    public async Task Dotnet_sdk_sends_auth_idempotency_correlation_and_maps_problem_details()
    {
        var handler = new StubHandler((req, _) =>
        {
            if (req.Method == HttpMethod.Get)
                return Json(new PagedResult<LinkListItemDto>([], 1, 20, 0));
            return Json(new { title = "Validation failed", status = 400, detail = "Invalid input", code = "validation", traceId = "trace-1", errors = new Dictionary<string, string[]> { ["slug"] = ["duplicate"] } }, HttpStatusCode.BadRequest);
        });
        var http = new HttpClient(handler) { BaseAddress = new Uri("https://tara.example/") };
        var options = new TaraLinkClientOptions
        {
            BaseAddress = new Uri("https://tara.example/"),
            ApiKeyProvider = _ => ValueTask.FromResult<string?>("tara_l4_test.secret"),
            DefaultCorrelationId = "corr-123",
        };
        var client = new TaraLinkClient(http, options);
        var page = await client.GetLinksAsync(Guid.NewGuid(), page: 2, pageSize: 50);
        Assert.Equal(0, page.Total);
        Assert.Equal("tara_l4_test.secret", handler.Requests[0].Headers.GetValues("X-Tara-Api-Key").Single());
        Assert.Equal("corr-123", handler.Requests[0].Headers.GetValues("X-Correlation-Id").Single());
        Assert.Contains("page=2&pageSize=50", handler.Requests[0].RequestUri!.Query);

        var env = Guid.NewGuid();
        var ex = await Assert.ThrowsAsync<TaraLinkApiException>(() =>
            client.CreateLinkAsync(env, new CreateLinkRequest("x", null, "slug", "https://dest.example.test"), "idem-1"));
        Assert.Equal(HttpStatusCode.BadRequest, ex.StatusCode);
        Assert.Equal("validation", ex.Code);
        Assert.Equal("trace-1", ex.TraceId);
        Assert.Equal("duplicate", ex.Errors["slug"].Single());
        Assert.Equal("idem-1", handler.Requests[1].Headers.GetValues("Idempotency-Key").Single());
        Assert.DoesNotContain("tara_l4_test.secret", ex.Message);
    }

    [Fact]
    public async Task Dotnet_sdk_retries_only_safe_or_idempotent_requests_and_respects_if_match()
    {
        var getCalls = 0;
        var postCalls = 0;
        var handler = new StubHandler((req, call) =>
        {
            if (req.Method == HttpMethod.Get && ++getCalls <= 2) return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
            if (req.Method == HttpMethod.Post) postCalls++;
            if (req.Method == HttpMethod.Post && postCalls <= 2 && req.Headers.Contains("Idempotency-Key"))
                return new HttpResponseMessage(HttpStatusCode.TooManyRequests);
            if (req.Method == HttpMethod.Post)
                return Json(new LinkDto(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "default", Guid.NewGuid(), "go.example", "slug", "https://go.example/slug",
                    "title", null, "https://dest.example.test", 302, "Active", true, false, null, null, null, null, [], new LinkQueryPolicyDto(), 0,
                    DateTime.UtcNow, "admin", DateTime.UtcNow, null, null, "\"etag\""), HttpStatusCode.Created);
            return Json(new LinkDto(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "default", Guid.NewGuid(), "go.example", "slug", "https://go.example/slug",
                "title", null, "https://dest.example.test", 302, "Active", true, false, null, null, null, null, [], new LinkQueryPolicyDto(), 0,
                DateTime.UtcNow, "admin", DateTime.UtcNow, null, null, "\"etag\""));
        });
        var http = new HttpClient(handler) { BaseAddress = new Uri("https://tara.example/") };
        var options = new TaraLinkClientOptions { BaseAddress = new Uri("https://tara.example/"), MaxRetries = 2, RetryBaseDelay = TimeSpan.FromMilliseconds(1), BearerTokenProvider = _ => ValueTask.FromResult<string?>("jwt") };
        var client = new TaraLinkClient(http, options);
        _ = await client.GetLinksAsync(Guid.NewGuid()); // 2 failures + success => 3 calls
        Assert.Equal(3, handler.Calls);
        _ = await client.CreateLinkAsync(Guid.NewGuid(), new CreateLinkRequest("t", null, "s", "https://dest.example.test"), "idem-retry");
        Assert.Equal(6, handler.Calls); // 2 retries + success
        _ = await client.UpdateLinkAsync(Guid.NewGuid(), Guid.NewGuid(), new UpdateLinkRequest(Title: "new"), "\"etag\"");
        Assert.Equal(7, handler.Calls); // no retry path needed, Authorization header present and If-Match sent
        Assert.Equal("Bearer", handler.Requests.Last().Headers.Authorization?.Scheme);
        Assert.Equal("\"etag\"", handler.Requests.Last().Headers.IfMatch.Single().ToString());
    }

    [Fact]
    public void Dotnet_sdk_di_registration_does_not_require_new_packages_and_registers_client()
    {
        var services = new ServiceCollection();
        services.AddTaraLinkClient(options =>
        {
            options.BaseAddress = new Uri("https://tara.example/");
            options.ApiKeyProvider = _ => ValueTask.FromResult<string?>("key");
        });
        using var provider = services.BuildServiceProvider();
        var client = provider.GetRequiredService<TaraLinkClient>();
        Assert.NotNull(client);
    }
}
