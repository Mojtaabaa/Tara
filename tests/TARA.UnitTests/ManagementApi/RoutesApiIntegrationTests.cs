using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using TARA.Contracts.Routing;

namespace TARA.UnitTests.ManagementApi;

public sealed class RoutesApiIntegrationTests(ManagementApiFactory factory) : IClassFixture<ManagementApiFactory>
{
    [Fact]
    public async Task Routes_crud_roundtrip()
    {
        var client = factory.CreateClient();
        var token = await LoginAsync(client);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var envId = Guid.Parse("11111111-1111-1111-1111-111111111101");
        const string clusterId = "smoke-p8-cluster";
        const string routeId = "smoke-p8-route";

        var clusterBody = new CreateClusterRequest(
            clusterId,
            "RoundRobin",
            [new DestinationDto("d1", "http://localhost:5999/", 1, true)]);

        using (var clusterResponse = await client.PostAsJsonAsync($"/api/v1/environments/{envId}/clusters", clusterBody))
        {
            var clusterText = await clusterResponse.Content.ReadAsStringAsync();
            Assert.True(
                clusterResponse.IsSuccessStatusCode || clusterResponse.StatusCode == System.Net.HttpStatusCode.Conflict,
                clusterText);
        }

        var createRoute = new CreateRouteRequest(routeId, clusterId, "/smoke-p8", null, 100, null);
        using (var createResponse = await client.PostAsJsonAsync($"/api/v1/environments/{envId}/routes", createRoute))
        {
            var text = await createResponse.Content.ReadAsStringAsync();
            Assert.True(createResponse.IsSuccessStatusCode, text);
        }

        using var getResponse = await client.GetAsync($"/api/v1/environments/{envId}/routes/{routeId}");
        Assert.True(getResponse.IsSuccessStatusCode);

        var updateRoute = new UpdateRouteRequest(clusterId, "/smoke-p8-v2", null, 101, null);
        using (var updateResponse = await client.PutAsJsonAsync($"/api/v1/environments/{envId}/routes/{routeId}", updateRoute))
        {
            Assert.True(updateResponse.IsSuccessStatusCode);
        }

        using var deleteResponse = await client.DeleteAsync($"/api/v1/environments/{envId}/routes/{routeId}");
        Assert.True(deleteResponse.IsSuccessStatusCode);
    }

    private static async Task<string> LoginAsync(HttpClient client)
    {
        using var loginResponse = await client.PostAsync(
            "/api/v1/auth/login",
            new StringContent(
                JsonSerializer.Serialize(new { username = "admin@tara.local", password = "Admin123!" }),
                Encoding.UTF8,
                "application/json"));
        loginResponse.EnsureSuccessStatusCode();
        var json = await loginResponse.Content.ReadFromJsonAsync<JsonElement>();
        return json.GetProperty("accessToken").GetString()
            ?? throw new InvalidOperationException("Missing accessToken.");
    }
}