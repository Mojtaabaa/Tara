using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TARA.Contracts.Auth;
using TARA.Persistence;

namespace TARA.UnitTests.Security;

public sealed class SensitiveDataLoggingIntegrationTests : IClassFixture<ManagementApiFactory>
{
    private readonly HttpClient _client;
    private readonly ManagementApiFactory _factory;

    public SensitiveDataLoggingIntegrationTests(ManagementApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Activity_log_redacts_nested_sensitive_request_body_fields()
    {
        var token = await LoginAsync("admin@tara.local", "Admin123!");
        using var create = new HttpRequestMessage(HttpMethod.Post, "/api/v1/environments");
        create.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        create.Content = JsonContent.Create(new { name = $"redaction-{Guid.NewGuid():N}", isProduction = false });
        var createResponse = await _client.SendAsync(create);
        createResponse.EnsureSuccessStatusCode();
        var environmentId = (await createResponse.Content.ReadFromJsonAsync<EnvironmentResponse>())!.Id;

        using var patch = new HttpRequestMessage(HttpMethod.Patch, $"/api/v1/environments/{environmentId:D}");
        patch.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        patch.Content = JsonContent.Create(new
        {
            name = "redacted-env",
            nested = new
            {
                password = "P@ssw0rd-Leak",
                apiKey = "api-key-leak",
                tokens = new[] { "tok-leak-1" },
            },
        });
        var patchResponse = await _client.SendAsync(patch);
        Assert.Equal(HttpStatusCode.OK, patchResponse.StatusCode);

        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TaraDbContext>();
        var log = await db.ActivityLogs
            .Where(a => a.Action.StartsWith("PATCH /api/v1/environments/"))
            .OrderByDescending(a => a.Id)
            .FirstAsync();

        Assert.NotNull(log.AfterJson);
        Assert.DoesNotContain("P@ssw0rd-Leak", log.AfterJson!, StringComparison.Ordinal);
        Assert.DoesNotContain("api-key-leak", log.AfterJson!, StringComparison.Ordinal);
        Assert.DoesNotContain("tok-leak-1", log.AfterJson!, StringComparison.Ordinal);
        Assert.Contains("[REDACTED]", log.AfterJson!, StringComparison.Ordinal);
    }

    private async Task<string> LoginAsync(string username, string password)
    {
        var response = await _client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginRequest(username, password));
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<LoginResponse>();
        return body!.AccessToken;
    }

    private sealed record EnvironmentResponse(Guid Id, string Name, bool IsProduction);
}
