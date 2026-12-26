using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using TARA.Common.Sandbox;

namespace TARA.UnitTests.ManagementApi;

[Collection(nameof(ReleaseRollbackApiIntegrationTests))]
public sealed class ReleaseRollbackApiIntegrationTests(ReleaseRollbackApiFixture fixture)
    : IClassFixture<ReleaseRollbackApiFixture>
{
    [Fact]
    public async Task Release_upsert_and_rollback_republishes_snapshot()
    {
        var client = fixture.Factory.CreateClient();
        var token = await LoginAsync(client);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        const string envId = "11111111-1111-1111-1111-111111111101";
        using var put = await client.PutAsJsonAsync(
            $"/api/v1/environments/{envId}/releases",
            new
            {
                routeId = "path-service-b",
                canaryClusterId = "cluster-api-b-canary",
                canaryWeightPercent = 10,
            });
        var putBody = await put.Content.ReadAsStringAsync();
        Assert.True(put.IsSuccessStatusCode, putBody);

        using var activeResp = await client.GetAsync($"/api/v1/environments/{envId}/publish/active");
        var activeBody = await activeResp.Content.ReadAsStringAsync();
        Assert.True(activeResp.IsSuccessStatusCode, activeBody);
        using var activeDoc = JsonDocument.Parse(activeBody);
        var versionBefore = activeDoc.RootElement.GetProperty("version").GetInt32();

        using var rollback = await client.PostAsync(
            $"/api/v1/environments/{envId}/releases/path-service-b/rollback",
            null);
        var rollbackBody = await rollback.Content.ReadAsStringAsync();
        Assert.True(rollback.IsSuccessStatusCode, rollbackBody);
        using var rbDoc = JsonDocument.Parse(rollbackBody);
        Assert.Equal(0, rbDoc.RootElement.GetProperty("policy").GetProperty("canaryWeightPercent").GetInt32());
        Assert.True(rbDoc.RootElement.GetProperty("publishedVersion").GetInt32() > versionBefore);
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

[CollectionDefinition(nameof(ReleaseRollbackApiIntegrationTests), DisableParallelization = true)]
public sealed class ReleaseRollbackApiCollection;

public sealed class ReleaseRollbackApiFixture : IDisposable
{
    public WebApplicationFactory<Program> Factory { get; } = CreateFactory();

    public void Dispose() => Factory.Dispose();

    private static WebApplicationFactory<Program> CreateFactory()
    {
        var repoRoot = ResolveRepoRoot();
        var sandboxRoot = Path.Combine(repoRoot, "sandbox");

        return new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.ConfigureAppConfiguration((_, config) =>
            {
                config.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["Tara:UseInMemoryDatabase"] = "true",
                    ["Tara:InMemoryDatabaseName"] = $"tara-release-rollback-{Guid.NewGuid():N}",
                    ["Tara:Pilot:SeedDefaults"] = "true",
                    ["Tara:Integrations:RabbitMq:Enabled"] = "false",
                    ["Tara:Jwt:Issuer"] = "TARA",
                    ["Tara:Jwt:Audience"] = "TARA.Console",
                    ["Tara:Jwt:SigningKey"] = "dev-only-signing-key-change-in-production-min-32-chars!!",
                    ["Tara:DevAuth:Users:0:Username"] = "admin@tara.local",
                    ["Tara:DevAuth:Users:0:Password"] = "Admin123!",
                    ["Tara:DevAuth:Users:0:Role"] = "Admin",
                    ["Tara:DevAuth:Users:0:DisplayName"] = "TARA Admin",
                });
            });
            builder.UseSetting(SandboxPathResolver.SandboxRootEnvironmentVariable, sandboxRoot);
        });
    }

    private static string ResolveRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "TARA.slnx")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("Could not locate TARA repository root (TARA.slnx).");
    }
}