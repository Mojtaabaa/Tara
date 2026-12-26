using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace TARA.UnitTests.ManagementApi;

public sealed class ManagementOpenApiDocumentTests(ManagementApiFactory factory)
    : IClassFixture<ManagementApiFactory>
{
    [Fact]
    public async Task OpenApi_v1_json_returns_success()
    {
        var client = factory.CreateClient();
        var response = await client.GetAsync("/openapi/v1.json");
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, body);
        Assert.Contains("\"openapi\"", body, StringComparison.Ordinal);
    }
}

public sealed class ManagementApiFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Tara:UseInMemoryDatabase"] = "true",
                ["Tara:InMemoryDatabaseName"] = $"tara-tests-{Guid.NewGuid():N}",
                ["Tara:Pilot:SeedDefaults"] = "false",
                ["Tara:Integrations:RabbitMq:Enabled"] = "false",
            });
        });
    }
}