using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using TARA.Common.Sandbox;

namespace TARA.UnitTests.ManagementApi;

[Collection(nameof(ConsoleSettingsApiIntegrationTests))]
public sealed class ConsoleSettingsApiIntegrationTests(ConsoleSettingsApiFixture fixture)
    : IClassFixture<ConsoleSettingsApiFixture>
{
    [Fact]
    public async Task Console_settings_anonymous_get_includes_default_dashboard_sla()
    {
        var client = fixture.Factory.CreateClient();
        using var response = await client.GetAsync("/api/v1/console/settings");
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, body);

        using var doc = JsonDocument.Parse(body);
        Assert.True(doc.RootElement.TryGetProperty("dashboardSla", out var sla));
        Assert.Equal(99, sla.GetProperty("availabilityWarnPercent").GetDouble());
        Assert.Equal(800, sla.GetProperty("latencyP95WarnMs").GetInt32());
    }

    [Fact]
    public async Task Console_settings_admin_can_persist_dashboard_sla()
    {
        var client = fixture.Factory.CreateClient();
        var token = await LoginAsync(client);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var payload = new
        {
            registrationEnabled = false,
            dashboardSla = new
            {
                availabilityWarnPercent = 98.5,
                availabilityCritPercent = 94,
                latencyP95WarnMs = 600,
                latencyP95CritMs = 1500,
            },
        };

        using var put = await client.PutAsJsonAsync("/api/v1/console/settings", payload);
        var putBody = await put.Content.ReadAsStringAsync();
        Assert.True(put.IsSuccessStatusCode, putBody);

        using var get = await client.GetAsync("/api/v1/console/settings");
        var getBody = await get.Content.ReadAsStringAsync();
        Assert.True(get.IsSuccessStatusCode, getBody);
        using var doc = JsonDocument.Parse(getBody);
        var sla = doc.RootElement.GetProperty("dashboardSla");
        Assert.Equal(600, sla.GetProperty("latencyP95WarnMs").GetInt32());
    }

    [Fact]
    public async Task Console_settings_sla_alert_test_requires_url()
    {
        var client = fixture.Factory.CreateClient();
        var token = await LoginAsync(client);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        using var response = await client.PostAsJsonAsync("/api/v1/console/settings/sla-alert/test", new { });
        Assert.Equal(System.Net.HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Console_settings_admin_can_persist_environment_sla_and_alert()
    {
        var client = fixture.Factory.CreateClient();
        var token = await LoginAsync(client);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var envId = Guid.NewGuid().ToString();
        var payload = new
        {
            registrationEnabled = true,
            dashboardSla = new
            {
                availabilityWarnPercent = 99,
                availabilityCritPercent = 95,
                latencyP95WarnMs = 800,
                latencyP95CritMs = 2000,
            },
            environmentDashboardSla = new Dictionary<string, object>
            {
                [envId] = new
                {
                    availabilityWarnPercent = 99.9,
                    availabilityCritPercent = 99,
                    latencyP95WarnMs = 400,
                    latencyP95CritMs = 1200,
                },
            },
            slaAlert = new
            {
                enabled = true,
                webhookUrl = "https://example.test/hooks/tara",
                alertAfterMinutes = 10,
            },
        };

        using var put = await client.PutAsJsonAsync("/api/v1/console/settings", payload);
        var putBody = await put.Content.ReadAsStringAsync();
        Assert.True(put.IsSuccessStatusCode, putBody);

        using var get = await client.GetAsync("/api/v1/console/settings");
        var getBody = await get.Content.ReadAsStringAsync();
        using var doc = JsonDocument.Parse(getBody);
        Assert.True(doc.RootElement.GetProperty("slaAlert").GetProperty("enabled").GetBoolean());
        var perEnv = doc.RootElement.GetProperty("environmentDashboardSla").GetProperty(envId);
        Assert.Equal(99.9, perEnv.GetProperty("availabilityWarnPercent").GetDouble());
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

[CollectionDefinition(nameof(ConsoleSettingsApiIntegrationTests), DisableParallelization = true)]
public sealed class ConsoleSettingsApiCollection;

public sealed class ConsoleSettingsApiFixture : IAsyncLifetime, IDisposable
{
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private readonly string _sandboxRoot = Path.Combine(Path.GetTempPath(), $"tara-console-settings-{Guid.NewGuid():N}");
    private string? _previousSandbox;
    public ManagementApiConsoleSettingsFactory Factory { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await Gate.WaitAsync();
        _previousSandbox = Environment.GetEnvironmentVariable(SandboxPathResolver.SandboxRootEnvironmentVariable);
        foreach (var folder in new[] { "TARA.Management.API", "TARA.Proxy.Host" })
        {
            var appDir = Path.Combine(_sandboxRoot, folder);
            Directory.CreateDirectory(appDir);
            File.WriteAllText(Path.Combine(appDir, "appsettings.json"), "{}");
        }

        Environment.SetEnvironmentVariable(SandboxPathResolver.SandboxRootEnvironmentVariable, _sandboxRoot);
        Factory = new ManagementApiConsoleSettingsFactory();
    }

    public Task DisposeAsync()
    {
        Factory.Dispose();
        Environment.SetEnvironmentVariable(SandboxPathResolver.SandboxRootEnvironmentVariable, _previousSandbox);
        Gate.Release();
        try
        {
            Directory.Delete(_sandboxRoot, recursive: true);
        }
        catch
        {
            // best-effort temp cleanup
        }

        return Task.CompletedTask;
    }

    public void Dispose() => Factory?.Dispose();
}

public sealed class ManagementApiConsoleSettingsFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Tara:UseInMemoryDatabase"] = "true",
                ["Tara:InMemoryDatabaseName"] = $"tara-console-settings-{Guid.NewGuid():N}",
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
    }
}