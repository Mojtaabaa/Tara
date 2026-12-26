using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using TARA.Contracts.Snapshots;

namespace TARA.UnitTests.ManagementApi;

public sealed class VersionsApiIntegrationTests(ManagementApiVersionsFactory factory)
    : IClassFixture<ManagementApiVersionsFactory>
{
    [Fact]
    public async Task Versions_list_returns_ok_for_environment()
    {
        var client = factory.CreateClient();
        var token = await LoginAsync(client);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var envId = Guid.Parse("11111111-1111-1111-1111-111111111101");
        using var response = await client.GetAsync($"/api/v1/environments/{envId}/versions");
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, body);

        var list = JsonSerializer.Deserialize<ConfigurationVersionListItemDto[]>(body, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
        });
        Assert.NotNull(list);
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

public sealed class ManagementApiVersionsFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Tara:UseInMemoryDatabase"] = "true",
                ["Tara:InMemoryDatabaseName"] = $"tara-versions-{Guid.NewGuid():N}",
                ["Tara:Pilot:SeedDefaults"] = "true",
                ["Tara:Integrations:RabbitMq:Enabled"] = "false",
            });
        });
    }
}