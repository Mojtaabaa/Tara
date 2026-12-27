using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TARA.Contracts.Auth;
using TARA.Contracts.Health;
using TARA.Contracts.Nodes;
using TARA.Persistence;
using TARA.Persistence.Entities;

namespace TARA.UnitTests.Nodes;

public class NodeSyncApiTests : IClassFixture<NodeSyncApiFactory>
{
    private readonly HttpClient _client;
    private readonly NodeSyncApiFactory _factory;

    public NodeSyncApiTests(NodeSyncApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Node_can_login_heartbeat_and_pull_snapshot_after_publish()
    {
        await SeedActiveSnapshotAsync();

        var nodeToken = await LoginNodeAsync(DevelopmentSeed.DefaultProxyNodeId, "dev-node-key-change-me");

        using (var heartbeat = new HttpRequestMessage(
                   HttpMethod.Post,
                   $"/api/v1/nodes/{DevelopmentSeed.DefaultProxyNodeId:D}/heartbeat"))
        {
            heartbeat.Headers.Authorization = new AuthenticationHeaderValue("Bearer", nodeToken);
            heartbeat.Content = JsonContent.Create(new NodeHeartbeatRequest(0, NodePresenceStates.Online));
            var heartbeatResponse = await _client.SendAsync(heartbeat);
            Assert.Equal(HttpStatusCode.NoContent, heartbeatResponse.StatusCode);
        }

        using (var wrongNode = new HttpRequestMessage(
                   HttpMethod.Post,
                   $"/api/v1/nodes/{Guid.NewGuid():D}/heartbeat"))
        {
            wrongNode.Headers.Authorization = new AuthenticationHeaderValue("Bearer", nodeToken);
            wrongNode.Content = JsonContent.Create(new NodeHeartbeatRequest(0, NodePresenceStates.Online));
            var wrongResponse = await _client.SendAsync(wrongNode);
            Assert.Equal(HttpStatusCode.Forbidden, wrongResponse.StatusCode);
        }

        using var snapshot = new HttpRequestMessage(
            HttpMethod.Get,
            $"/api/v1/nodes/{DevelopmentSeed.DefaultProxyNodeId:D}/snapshot");
        snapshot.Headers.Authorization = new AuthenticationHeaderValue("Bearer", nodeToken);
        var snapshotResponse = await _client.SendAsync(snapshot);
        Assert.Equal(HttpStatusCode.OK, snapshotResponse.StatusCode);
        Assert.NotNull(snapshotResponse.Headers.ETag);

        using var healthRequest = new HttpRequestMessage(
            HttpMethod.Get,
            $"/api/v1/environments/{DevelopmentSeed.DefaultEnvironmentId:D}/health");
        healthRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", nodeToken);
        var healthResponse = await _client.SendAsync(healthRequest);
        Assert.Equal(HttpStatusCode.Forbidden, healthResponse.StatusCode);

        var adminToken = await LoginAdminAsync();
        using var healthViewer = new HttpRequestMessage(
            HttpMethod.Get,
            $"/api/v1/environments/{DevelopmentSeed.DefaultEnvironmentId:D}/health");
        healthViewer.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        var healthOk = await _client.SendAsync(healthViewer);
        healthOk.EnsureSuccessStatusCode();
        var summary = await healthOk.Content.ReadFromJsonAsync<EnvironmentHealthSummaryDto>();
        Assert.NotNull(summary);
        Assert.False(string.IsNullOrEmpty(summary!.Status));
    }

    [Fact]
    public async Task Snapshot_etag_changes_with_version_even_when_reverse_proxy_sha_is_identical()
    {
        await SeedActiveSnapshotAsync();
        var nodeToken = await LoginNodeAsync(DevelopmentSeed.DefaultProxyNodeId, "dev-node-key-change-me");

        async Task<(HttpResponseMessage Response, string? ETag)> PullAsync(string? ifNoneMatch)
        {
            var request = new HttpRequestMessage(
                HttpMethod.Get,
                $"/api/v1/nodes/{DevelopmentSeed.DefaultProxyNodeId:D}/snapshot");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", nodeToken);
            if (!string.IsNullOrEmpty(ifNoneMatch))
                request.Headers.TryAddWithoutValidation("If-None-Match", ifNoneMatch);
            var response = await _client.SendAsync(request);
            return (response, response.Headers.ETag?.Tag);
        }

        string firstEtag;
        var first = await PullAsync(null);
        using (first.Response)
        {
            Assert.Equal(HttpStatusCode.OK, first.Response.StatusCode);
            firstEtag = first.ETag!;
            Assert.False(string.IsNullOrWhiteSpace(firstEtag));
        }

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<TaraDbContext>();
            var envId = DevelopmentSeed.DefaultEnvironmentId;
            var state = await db.EnvironmentStates.SingleAsync(s => s.EnvironmentId == envId);
            var latest = await db.ConfigurationVersions
                .Where(v => v.EnvironmentId == envId)
                .OrderByDescending(v => v.VersionNumber)
                .FirstAsync();
            var nextVersion = latest.VersionNumber + 1;
            db.ConfigurationVersions.Add(new ConfigurationVersionRecord
            {
                Id = Guid.NewGuid(),
                EnvironmentId = envId,
                VersionNumber = nextVersion,
                Sha256 = latest.Sha256,
                PayloadJson = latest.PayloadJson,
                CreatedUtc = DateTime.UtcNow,
            });
            state.ActiveVersionNumber = nextVersion;
            state.ActiveSha256 = latest.Sha256;
            await db.SaveChangesAsync();
        }

        // Same reverse-proxy SHA (e.g. link-only change) must still yield a new ETag for the new version.
        string secondEtag;
        var second = await PullAsync(firstEtag);
        using (second.Response)
        {
            Assert.Equal(HttpStatusCode.OK, second.Response.StatusCode);
            secondEtag = second.ETag!;
            Assert.NotEqual(firstEtag, secondEtag);
        }

        var unchanged = await PullAsync(secondEtag);
        using (unchanged.Response)
            Assert.Equal(HttpStatusCode.NotModified, unchanged.Response.StatusCode);
    }

    private async Task<string> LoginAdminAsync()
    {
        var response = await _client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginRequest("admin@tara.local", "Admin123!"));
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<LoginResponse>();
        return body!.AccessToken;
    }

    private async Task SeedActiveSnapshotAsync()
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TaraDbContext>();
        var envId = DevelopmentSeed.DefaultEnvironmentId;
        var sha256 = new string('a', 64);
        const string payload = """{"ReverseProxy":{"Routes":{},"Clusters":{}}}""";

        if (!await db.EnvironmentStates.AnyAsync(s => s.EnvironmentId == envId))
        {
            db.ConfigurationVersions.Add(new ConfigurationVersionRecord
            {
                Id = Guid.NewGuid(),
                EnvironmentId = envId,
                VersionNumber = 1,
                Sha256 = sha256,
                PayloadJson = payload,
                CreatedUtc = DateTime.UtcNow,
            });
            db.EnvironmentStates.Add(new EnvironmentStateRecord
            {
                EnvironmentId = envId,
                ActiveVersionNumber = 1,
                ActiveSha256 = sha256,
            });
            await db.SaveChangesAsync();
        }
    }

    private async Task<string> LoginNodeAsync(Guid nodeId, string apiKey)
    {
        var response = await _client.PostAsJsonAsync(
            "/api/v1/auth/node-login",
            new NodeLoginRequest(nodeId, apiKey));
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<NodeLoginResponse>();
        return body!.AccessToken;
    }
}

public sealed class NodeSyncApiFactory : WebApplicationFactory<Program>
{
    static NodeSyncApiFactory()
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
        var inMemoryDbName = $"node-sync-{Guid.NewGuid():N}";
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
                ["Tara:Jwt:NodeAudience"] = "TARA.Node",
                ["Tara:Jwt:SigningKey"] = "dev-only-signing-key-change-in-production-min-32-chars!!",
                ["Tara:DevAuth:Users:0:Username"] = "admin@tara.local",
                ["Tara:DevAuth:Users:0:Password"] = "Admin123!",
                ["Tara:DevAuth:Users:0:Role"] = "Admin",
                ["Tara:DevAuth:Users:0:DisplayName"] = "TARA Admin",
                ["Tara:DevAuth:Nodes:0:NodeId"] = DevelopmentSeed.DefaultProxyNodeId.ToString("D"),
                ["Tara:DevAuth:Nodes:0:ApiKey"] = "dev-node-key-change-me",
                ["Tara:DevAuth:Nodes:0:EnvironmentId"] = DevelopmentSeed.DefaultEnvironmentId.ToString("D"),
            });
        });
    }
}