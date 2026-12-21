using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using TARA.Contracts.Auth;
using TARA.Persistence;

namespace TARA.UnitTests.Security;

public class ManagementApiRbacTests : IClassFixture<ManagementApiFactory>
{
    private readonly HttpClient _client;
    private readonly ManagementApiFactory _factory;

    public ManagementApiRbacTests(ManagementApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Unauthenticated_clusters_list_returns_401()
    {
        var response = await _client.GetAsync(
            "/api/v1/environments/11111111-1111-1111-1111-111111111101/clusters");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Viewer_cannot_create_cluster_returns_403()
    {
        var token = await LoginAsync("viewer@tara.local", "Viewer123!");
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            "/api/v1/environments/11111111-1111-1111-1111-111111111101/clusters");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Content = JsonContent.Create(new
        {
            id = "test-cluster",
            policy = "RoundRobin",
            destinations = new[]
            {
                new { id = "d1", address = "http://127.0.0.1:5101/", weight = 100, enabled = true },
            },
        });

        var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);

        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TaraDbContext>();
        Assert.True(await db.AuditLogs.AnyAsync(a => a.Outcome == "Forbidden"));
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
}

public sealed class ManagementApiFactory : WebApplicationFactory<Program>
{
    static ManagementApiFactory()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var sandbox = Path.Combine(dir.FullName, "sandbox");
            if (Directory.Exists(sandbox))
            {
                Environment.SetEnvironmentVariable("TARA_SANDBOX_ROOT", sandbox);
                break;
            }

            dir = dir.Parent;
        }
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        var inMemoryDbName = $"rbac-{Guid.NewGuid():N}";
        builder.UseEnvironment("Development");
        builder.UseSetting("Tara:UseInMemoryDatabase", "true");
        builder.UseSetting("Tara:InMemoryDatabaseName", inMemoryDbName);
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Tara:UseInMemoryDatabase"] = "true",
                ["Tara:InMemoryDatabaseName"] = inMemoryDbName,
                ["Tara:Jwt:Issuer"] = "TARA",
                ["Tara:Jwt:Audience"] = "TARA.Console",
                ["Tara:Jwt:SigningKey"] = "dev-only-signing-key-change-in-production-min-32-chars!!",
                ["Tara:DevAuth:Users:0:Username"] = "viewer@tara.local",
                ["Tara:DevAuth:Users:0:Password"] = "Viewer123!",
                ["Tara:DevAuth:Users:0:Role"] = "Viewer",
                ["Tara:DevAuth:Users:0:DisplayName"] = "TARA Viewer",
                ["Tara:DevAuth:Users:1:Username"] = "admin@tara.local",
                ["Tara:DevAuth:Users:1:Password"] = "Admin123!",
                ["Tara:DevAuth:Users:1:Role"] = "Admin",
                ["Tara:DevAuth:Users:1:DisplayName"] = "TARA Admin",
            });
        });
    }
}