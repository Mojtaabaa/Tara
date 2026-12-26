using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace TARA.UnitTests.ManagementApi;

[Collection(nameof(ConsoleSettingsApiIntegrationTests))]
public sealed class PublishApiIntegrationTests(ConsoleSettingsApiFixture fixture)
    : IClassFixture<ConsoleSettingsApiFixture>
{
    private const string EnvId = "11111111-1111-1111-1111-111111111101";

    [Fact]
    public async Task Validate_plan_and_create_approval_follow_snapshot_pipeline()
    {
        var client = fixture.Factory.CreateClient();
        var token = await LoginAsync(client);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var clusterId = $"pub-{Guid.NewGuid():N}"[..20];
        using var createCluster = await client.PostAsJsonAsync(
            $"/api/v1/environments/{EnvId}/clusters",
            new
            {
                id = clusterId,
                policy = "RoundRobin",
                destinations = new[]
                {
                    new { id = "d1", address = "http://127.0.0.1:5999/", weight = 1, enabled = true },
                },
            });
        Assert.True(createCluster.IsSuccessStatusCode, await createCluster.Content.ReadAsStringAsync());

        var routeId = $"r-{Guid.NewGuid():N}"[..20];
        using var createRoute = await client.PostAsJsonAsync(
            $"/api/v1/environments/{EnvId}/routes",
            new
            {
                id = routeId,
                clusterId,
                matchPath = $"/{routeId}/{{**catch-all}}",
                matchHosts = (string[]?)null,
                order = 100,
                pathRemovePrefix = (string?)null,
            });
        Assert.True(createRoute.IsSuccessStatusCode, await createRoute.Content.ReadAsStringAsync());

        using var validate = await client.PostAsync(
            $"/api/v1/environments/{EnvId}/publish/validate",
            null);
        var validateBody = await validate.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, validate.StatusCode);
        using (var validateDoc = JsonDocument.Parse(validateBody))
        {
            Assert.True(validateDoc.RootElement.GetProperty("valid").GetBoolean());
        }

        using var plan = await client.PostAsync(
            $"/api/v1/environments/{EnvId}/publish/plan",
            null);
        var planBody = await plan.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, plan.StatusCode);
        using (var planDoc = JsonDocument.Parse(planBody))
        {
            Assert.True(planDoc.RootElement.GetProperty("nextVersion").GetInt32() >= 1);
            Assert.Equal(0, planDoc.RootElement.GetProperty("validationErrors").GetArrayLength());
        }

        using var approval = await client.PostAsync(
            $"/api/v1/environments/{EnvId}/publish/approvals",
            null);
        var approvalBody = await approval.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, approval.StatusCode);
        using (var approvalDoc = JsonDocument.Parse(approvalBody))
        {
            Assert.False(string.IsNullOrWhiteSpace(approvalDoc.RootElement.GetProperty("approvalId").GetString()));
        }
    }

  [Fact]
    public async Task Validate_without_clusters_returns_bad_request_errors()
    {
        var client = fixture.Factory.CreateClient();
        var token = await LoginAsync(client);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var envName = $"empty-{Guid.NewGuid():N}"[..32];
        using var createEnv = await client.PostAsJsonAsync(
            "/api/v1/environments",
            new { name = envName, isProduction = false });
        Assert.True(createEnv.IsSuccessStatusCode, await createEnv.Content.ReadAsStringAsync());
        var envJson = await createEnv.Content.ReadFromJsonAsync<JsonElement>();
        var newEnvId = envJson.GetProperty("id").GetGuid();

        using var validate = await client.PostAsync(
            $"/api/v1/environments/{newEnvId}/publish/validate",
            null);
        Assert.Equal(HttpStatusCode.BadRequest, validate.StatusCode);
        var body = await validate.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(body);
        Assert.True(doc.RootElement.TryGetProperty("errors", out var errors));
        Assert.Equal(JsonValueKind.Array, errors.ValueKind);
        Assert.True(errors.GetArrayLength() > 0);
    }

    private static async Task<string> LoginAsync(HttpClient client)
    {
        using var loginResponse = await client.PostAsync(
            "/api/v1/auth/login",
            new StringContent(
                """{"username":"admin@tara.local","password":"Admin123!"}""",
                Encoding.UTF8,
                "application/json"));
        loginResponse.EnsureSuccessStatusCode();
        var json = await loginResponse.Content.ReadFromJsonAsync<JsonElement>();
        return json.GetProperty("accessToken").GetString()
            ?? throw new InvalidOperationException("Missing accessToken.");
    }
}