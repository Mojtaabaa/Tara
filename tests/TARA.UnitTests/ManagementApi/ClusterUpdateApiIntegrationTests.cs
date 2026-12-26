using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace TARA.UnitTests.ManagementApi;

[Collection(nameof(ClusterUpdateApiIntegrationTests))]
public sealed class ClusterUpdateApiIntegrationTests(ConsoleSettingsApiFixture fixture)
    : IClassFixture<ConsoleSettingsApiFixture>
{
    [Fact]
    public async Task Cluster_put_updates_policy_on_in_memory_database()
    {
        var client = fixture.Factory.CreateClient();
        var token = await LoginAsync(client);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        const string envId = "11111111-1111-1111-1111-111111111101";
        var clusterId = $"smoke-cluster-{Guid.NewGuid():N}"[..24];

        using var create = await client.PostAsJsonAsync(
            $"/api/v1/environments/{envId}/clusters",
            new
            {
                id = clusterId,
                policy = "RoundRobin",
                destinations = new[]
                {
                    new { id = "d1", address = "http://127.0.0.1:5999/", weight = 1, enabled = true },
                },
            });
        Assert.True(create.IsSuccessStatusCode, await create.Content.ReadAsStringAsync());

        using var update = await client.PutAsJsonAsync(
            $"/api/v1/environments/{envId}/clusters/{clusterId}",
            new
            {
                policy = "AdaptiveWeighted",
                destinations = new[]
                {
                    new { id = "d1", address = "http://127.0.0.1:5999/", weight = 1, enabled = true },
                },
                sessionAffinityEnabled = false,
            });
        var body = await update.Content.ReadAsStringAsync();
        Assert.True(update.IsSuccessStatusCode, body);
        using var doc = JsonDocument.Parse(body);
        Assert.Equal("AdaptiveWeighted", doc.RootElement.GetProperty("policy").GetString());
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

[CollectionDefinition(nameof(ClusterUpdateApiIntegrationTests), DisableParallelization = true)]
public sealed class ClusterUpdateApiCollection;