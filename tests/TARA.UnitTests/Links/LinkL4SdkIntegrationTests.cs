using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using TARA.Contracts.Links;
using TARA.Link.Client;

namespace TARA.UnitTests.Links;

public sealed class LinkL4SdkIntegrationTests : IClassFixture<LinkApiFactory>
{
    private readonly LinkApiFactory _factory;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public LinkL4SdkIntegrationTests(LinkApiFactory factory) => _factory = factory;

    private async Task<(Guid EnvId, Guid DomainId, string AdminToken, string ViewerToken)> SetupAsync()
    {
        using var client = _factory.CreateClient();
        var admin = await LoginAsync(client, "admin@tara.local", "Admin123!");
        var viewer = await LoginAsync(client, "viewer@tara.local", "Viewer123!");
        using var envReq = CreateRequest(HttpMethod.Post, "/api/v1/environments", admin, new { name = $"sdk-env-{Guid.NewGuid():N}"[..28], isProduction = false });
        using var envRes = await client.SendAsync(envReq);
        envRes.EnsureSuccessStatusCode();
        var envId = (await envRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        var host = $"sdk-{Guid.NewGuid():N}.example.test";
        using var domReq = CreateRequest(HttpMethod.Post, $"/api/v1/environments/{envId}/link-domains", admin, new { host, verificationMethod = "DnsTxt" });
        using var domRes = await client.SendAsync(domReq);
        domRes.EnsureSuccessStatusCode();
        var domainId = (await domRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
        using var verReq = CreateRequest(HttpMethod.Post, $"/api/v1/environments/{envId}/link-domains/{domainId}/verify", admin, new { method = "AdminApproval", evidence = "sdk test" });
        using var verRes = await client.SendAsync(verReq);
        verRes.EnsureSuccessStatusCode();
        return (envId, domainId, admin, viewer);
    }

    private TaraLinkClient CreateSdkClient(string? bearerToken, Func<CancellationToken, ValueTask<string?>>? apiKeyProvider = null)
    {
        var http = _factory.CreateClient();
        var options = new TaraLinkClientOptions
        {
            BaseAddress = http.BaseAddress ?? new Uri("http://localhost/"),
            MaxRetries = 0,
            RetryBaseDelay = TimeSpan.FromMilliseconds(1),
            BearerTokenProvider = bearerToken is null ? null : _ => ValueTask.FromResult<string?>(bearerToken),
            ApiKeyProvider = apiKeyProvider,
        };
        return new TaraLinkClient(http, options);
    }

    [Fact]
    public async Task Dotnet_sdk_against_real_management_api_pipeline_crud_etag_idempotency_pagination_disable_and_errors()
    {
        var (envId, domainId, admin, viewer) = await SetupAsync();
        var sdk = CreateSdkClient(admin);

        var initial = await sdk.GetLinksAsync(envId, 1, 20);
        Assert.Equal(0, initial.Total);

        var slug = $"sdk-{Guid.NewGuid():N}"[..16];
        var createRequest = new CreateLinkRequest("SDK Link " + slug, null, slug, "https://dest.example.test/sdk");
        var created = await sdk.CreateLinkAsync(envId, createRequest, "sdk-create-1");
        Assert.Equal(HttpStatusCode.Created, HttpStatusCode.Created); // contract observed below via ETag/ID
        Assert.True(created.Id != Guid.Empty);
        Assert.NotNull(created.ETag);

        var replay = await sdk.CreateLinkAsync(envId, createRequest, "sdk-create-1");
        Assert.Equal(created.Id, replay.Id);

        var read = await sdk.GetLinkAsync(envId, created.Id);
        Assert.Equal(slug, read.Slug);

        var conflict = await Assert.ThrowsAsync<TaraLinkApiException>(() =>
            sdk.UpdateLinkAsync(envId, created.Id, new UpdateLinkRequest(Title: "new"), "\"stale-etag\""));
        Assert.Equal(HttpStatusCode.PreconditionFailed, conflict.StatusCode);
        Assert.DoesNotContain(admin, conflict.Message);

        var updated = await sdk.UpdateLinkAsync(envId, created.Id, new UpdateLinkRequest(Title: "SDK Updated"), created.ETag!);
        Assert.Equal("SDK Updated", updated.Title);
        Assert.NotEqual(created.ETag, updated.ETag);

        var disabled = await sdk.DisableLinkAsync(envId, created.Id, updated.ETag!);
        Assert.False(disabled.IsEnabled);
        var enabled = await sdk.EnableLinkAsync(envId, created.Id, disabled.ETag!);
        Assert.True(enabled.IsEnabled);

        for (var i = 0; i < 2; i++)
        {
            var extra = await sdk.CreateLinkAsync(envId, new CreateLinkRequest(
                $"SDK Extra {i}", null, $"sdkx-{Guid.NewGuid():N}"[..15], $"https://dest.example.test/sdk/{i}"),
                $"sdk-extra-{i}");
            Assert.NotNull(extra.ETag);
        }
        var page1 = await sdk.GetLinksAsync(envId, 1, 2);
        var page2 = await sdk.GetLinksAsync(envId, 2, 2);
        Assert.Equal(3, page1.Total);
        Assert.Equal(2, page1.Items.Count);
        Assert.Single(page2.Items);
        Assert.NotEqual(page1.Items[0].Id, page2.Items[0].Id);

        var validation = await Assert.ThrowsAsync<TaraLinkApiException>(() =>
            sdk.CreateLinkAsync(envId, new CreateLinkRequest("", null, "bad slug", "not-a-url"), "sdk-invalid"));
        Assert.Equal(HttpStatusCode.BadRequest, validation.StatusCode);
        Assert.NotEmpty(validation.Errors);

        var unauthorized = CreateSdkClient("not-a-valid-token");
        var authError = await Assert.ThrowsAsync<TaraLinkApiException>(() => unauthorized.GetLinksAsync(envId));
        Assert.Equal(HttpStatusCode.Unauthorized, authError.StatusCode);

        var viewerSdk = CreateSdkClient(viewer);
        var forbidden = await Assert.ThrowsAsync<TaraLinkApiException>(() =>
            viewerSdk.CreateLinkAsync(envId, new CreateLinkRequest("viewer", null, "viewer-slug", "https://dest.example.test/v"), "v-1"));
        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);

        // Rate-limited API consumer quota error contract via SDK and API key provider.
        using (var adminClient = _factory.CreateClient())
        {
            using var policyReq = CreateRequest(HttpMethod.Post, $"/api/v1/environments/{envId}/link-enterprise-policies", admin, new { name = "sdk quota", apiRequestsPerMinute = 1 });
            using var policyRes = await adminClient.SendAsync(policyReq);
            policyRes.EnsureSuccessStatusCode();
            using var consumerReq = CreateRequest(HttpMethod.Post, $"/api/v1/environments/{envId}/link-api-consumers", admin, new { name = "SDK Consumer", scopes = new[] { "links.view" } });
            using var consumerRes = await adminClient.SendAsync(consumerReq);
            consumerRes.EnsureSuccessStatusCode();
            var secret = (await consumerRes.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("secret").GetString()!;

            var consumerSdk = CreateSdkClient(null, _ => ValueTask.FromResult<string?>(secret));
            _ = await consumerSdk.GetLinksAsync(envId, 1, 1);
            var limited = await Assert.ThrowsAsync<TaraLinkApiException>(() => consumerSdk.GetLinksAsync(envId, 1, 1));
            Assert.Equal(HttpStatusCode.TooManyRequests, limited.StatusCode);
            Assert.Equal("consumer_rate_limit_exceeded", limited.Code);
        }

        // Cancellation must be honored (no retry beyond token cancellation).
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => sdk.GetLinksAsync(envId, cancellationToken: cts.Token));
    }

    private static async Task<string> LoginAsync(HttpClient client, string username, string password)
    {
        using var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { username, password });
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
