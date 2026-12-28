using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace TARA.UnitTests.Links;

public class LinkApiFactory : WebApplicationFactory<Program>
{
    private readonly string _dbName = $"tara-link-{Guid.NewGuid():N}";
    private readonly bool _enabled;

    public LinkApiFactory() : this(true)
    {
    }

    protected LinkApiFactory(bool enabled)
    {
        _enabled = enabled;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("Tara:UseInMemoryDatabase", "true");
        builder.UseSetting("Tara:InMemoryDatabaseName", _dbName);
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Tara:UseInMemoryDatabase"] = "true",
                ["Tara:InMemoryDatabaseName"] = _dbName,
                ["Tara:Pilot:SeedDefaults"] = "false",
                ["Tara:Integrations:RabbitMq:Enabled"] = "false",
                ["Tara:Link:Enabled"] = _enabled ? "true" : "false",
                ["Tara:Link:PublicScheme"] = "https",
                ["Tara:Link:Analytics:Enabled"] = "true",
                ["Tara:Link:Analytics:IngestApiKey"] = "test-only-link-ingest-key",
                ["Tara:Link:Resolver:ApiKey"] = "test-only-link-ingest-key",
                ["Tara:Link:Qr:Enabled"] = "true",
                ["Tara:Link:Password:Enabled"] = "true",
                ["Tara:Link:Usage:Enabled"] = "true",
                ["Tara:Link:AccessPolicy:Enabled"] = "true",
                ["Tara:Link:BotDetection:Enabled"] = "true",
                ["Tara:Link:GeoIp:Enabled"] = "false",
                ["Tara:Link:Bulk:Enabled"] = "true",
                ["Tara:Link:Retention:Enabled"] = "true",
                ["Tara:Link:Jobs:WorkerEnabled"] = "false",
                ["Tara:Link:Analytics:RollupsEnabled"] = "false",
                ["Tara:Link:Analytics:RabbitMq:Enabled"] = "false",
                ["Tara:Link:Routing:Enabled"] = "true",
                ["Tara:Link:Routing:ExperimentsEnabled"] = "true",
                ["Tara:Link:Health:Enabled"] = "true",
                ["Tara:Link:Health:ProbeWorkerEnabled"] = "false",
                ["Tara:Link:Routing:AllowedHeaders:0"] = "x-tara-segment",
                ["Tara:Link:Routing:AllowedHeaders:1"] = "x-tara-cohort",
                ["Tara:Link:Routing:AllowedHeaders:2"] = "accept-language",
                ["Tara:Link:Routing:TrustedNetworks:0"] = "10.99.0.0/16",
                ["Tara:Link:Enterprise:Enabled"] = "true",
                ["Tara:Link:Enterprise:PoliciesEnabled"] = "true",
                ["Tara:Link:Enterprise:ApplicationsEnabled"] = "true",
                ["Tara:Link:Enterprise:ApiConsumersEnabled"] = "true",
                ["Tara:Link:Enterprise:WebhooksEnabled"] = "true",
                ["Tara:Link:Enterprise:CampaignsEnabled"] = "true",
                ["Tara:Link:Enterprise:ConversionsEnabled"] = "true",
                ["Tara:Link:Enterprise:NotificationsEnabled"] = "true",
                ["Tara:Link:Enterprise:ScheduledReportsEnabled"] = "true",
                ["Tara:Link:Enterprise:DashboardEnabled"] = "true",
                ["Tara:Link:Enterprise:AutomationEnabled"] = "true",
                ["Tara:Link:Webhooks:SecretEncryptionKey"] = "test-only-webhook-secret-key-for-l4-tests!!",
                ["Tara:Link:Webhooks:AllowPrivateNetworks"] = "true",
                ["Tara:Link:Webhooks:WorkerIntervalSeconds"] = "1",
                ["Tara:Link:Notifications:WorkerIntervalSeconds"] = "1",
                ["Tara:Link:ScheduledReports:WorkerIntervalSeconds"] = "2",
                ["Tara:Link:Automation:WorkerIntervalSeconds"] = "60",
                ["Tara:Jwt:Issuer"] = "TARA",
                ["Tara:Jwt:Audience"] = "TARA.Console",
                ["Tara:Jwt:SigningKey"] = "dev-only-signing-key-change-in-production-min-32-chars!!",
                ["Tara:DevAuth:Users:0:Username"] = "admin@tara.local",
                ["Tara:DevAuth:Users:0:Password"] = "Admin123!",
                ["Tara:DevAuth:Users:0:Role"] = "Admin",
                ["Tara:DevAuth:Users:0:DisplayName"] = "TARA Admin",
                ["Tara:DevAuth:Users:1:Username"] = "viewer@tara.local",
                ["Tara:DevAuth:Users:1:Password"] = "Viewer123!",
                ["Tara:DevAuth:Users:1:Role"] = "Viewer",
                ["Tara:DevAuth:Users:1:DisplayName"] = "TARA Viewer",
                ["Tara:DevAuth:Users:2:Username"] = "tenant-a@tara.local",
                ["Tara:DevAuth:Users:2:Password"] = "TenantA123!",
                ["Tara:DevAuth:Users:2:Role"] = "TenantOperator",
                ["Tara:DevAuth:Users:2:DisplayName"] = "Tenant A Operator",
                ["Tara:DevAuth:Users:2:TenantExternalKey"] = "tenant-a",
                ["Tara:DevAuth:Users:3:Username"] = "tenant-b@tara.local",
                ["Tara:DevAuth:Users:3:Password"] = "TenantB123!",
                ["Tara:DevAuth:Users:3:Role"] = "TenantOperator",
                ["Tara:DevAuth:Users:3:DisplayName"] = "Tenant B Operator",
                ["Tara:DevAuth:Users:3:TenantExternalKey"] = "tenant-b",
            });
        });
    }
}
