using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using TARA.Contracts.Links;

namespace TARA.UnitTests.Links;

internal static class LinkL2TestHelpers
{
    public async static Task<string> LoginAsync(HttpClient client, string username, string password)
    {
        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new { username, password });
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return body.GetProperty("accessToken").GetString()!;
    }

    public static async Task<Guid> CreateEnvironmentAsync(HttpClient client, string token)
    {
        using var response = await SendAsync(client, HttpMethod.Post, "/api/v1/environments", token,
            new { name = $"l2-env-{Guid.NewGuid():N}"[..28], isProduction = false });
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        return body.GetProperty("id").GetGuid();
    }

    public static async Task<Guid> CreateTenantAsync(HttpClient client, string token, Guid envId, string externalKey)
    {
        using var response = await SendAsync(client, HttpMethod.Post,
            $"/api/v1/environments/{envId}/gateway/tenants", token, new { externalKey });
        var raw = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, raw);
        using var doc = JsonDocument.Parse(raw);
        return doc.RootElement.GetProperty("id").GetGuid();
    }

    public static async Task<LinkDomainDto> CreateVerifiedDomainAsync(
        HttpClient client, string token, Guid envId, string host, Guid? tenantId = null)
    {
        using var create = await SendAsync(client, HttpMethod.Post,
            $"/api/v1/environments/{envId}/link-domains", token,
            new { host, tenantId, verificationMethod = "DnsTxt" });
        var createBody = await create.Content.ReadAsStringAsync();
        Assert.True(create.StatusCode == HttpStatusCode.Created, createBody);
        var domain = (await create.Content.ReadFromJsonAsync<LinkDomainDto>())!;
        using var verify = await SendAsync(client, HttpMethod.Post,
            $"/api/v1/environments/{envId}/link-domains/{domain.Id}/verify", token,
            new { method = "AdminApproval", evidence = "internal domain approved by test" });
        var verifyBody = await verify.Content.ReadAsStringAsync();
        Assert.True(verify.StatusCode == HttpStatusCode.OK, verifyBody);
        return (await verify.Content.ReadFromJsonAsync<LinkDomainDto>())!;
    }

    public static async Task<LinkDto> CreateLinkAsync(
        HttpClient client, string token, Guid envId, Guid domainId, string slug, string destination,
        object? extra = null)
    {
        var body = new Dictionary<string, object?>
        {
            ["title"] = $"Link {slug}",
            ["domainId"] = domainId,
            ["slug"] = slug,
            ["destinationUrl"] = destination,
        };
        if (extra is not null)
        {
            foreach (var property in extra.GetType().GetProperties())
                body[property.Name[..1].ToLowerInvariant() + property.Name[1..]] = property.GetValue(extra);
        }

        using var response = await SendAsync(client, HttpMethod.Post, $"/api/v1/environments/{envId}/links", token, body);
        var raw = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.Created, raw);
        return (await response.Content.ReadFromJsonAsync<LinkDto>())!;
    }

    public static async Task<HttpResponseMessage> SendAsync(
        HttpClient client, HttpMethod method, string url, string token, object? body = null,
        string? ifMatch = null, Dictionary<string, string>? headers = null)
    {
        using var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (!string.IsNullOrWhiteSpace(ifMatch))
            request.Headers.TryAddWithoutValidation("If-Match", ifMatch);
        if (headers is not null)
        {
            foreach (var pair in headers)
                request.Headers.TryAddWithoutValidation(pair.Key, pair.Value);
        }

        if (body is not null)
            request.Content = JsonContent.Create(body);
        return await client.SendAsync(request);
    }

    public static async Task<HttpResponseMessage> PostInternalAsync(HttpClient client, string path, object body, string? nodeKey)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = JsonContent.Create(body) };
        if (nodeKey is not null)
            request.Headers.TryAddWithoutValidation("X-Tara-Link-Node-Key", nodeKey);
        return await client.SendAsync(request);
    }

    public static async Task<HttpResponseMessage> PostJsonWithAuthAsync(HttpClient client, string path, string token, object? body = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body is not null) request.Content = JsonContent.Create(body);
        return await client.SendAsync(request);
    }
}
