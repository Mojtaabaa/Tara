using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TARA.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class L4_Enterprise : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ApplicationId",
                schema: "links",
                table: "Links",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ArchivedUtc",
                schema: "links",
                table: "Links",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Owner",
                schema: "links",
                table: "Links",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ApiConsumers",
                schema: "links",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EnvironmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ApplicationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Name = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    KeyPrefix = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    KeyHash = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    ScopesJson = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    AllowedIpCidrsJson = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    ExpiresUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RevokedUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastUsedUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RotatedFromId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    TotalRequests = table.Column<long>(type: "bigint", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApiConsumers", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ApiConsumerUsage",
                schema: "links",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ConsumerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EnvironmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    HourUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Requests = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ApiConsumerUsage", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Applications",
                schema: "links",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EnvironmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    ExternalKey = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    Owner = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    DefaultDomainId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DefaultPolicyId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    UpdatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedBy = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Applications", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Campaigns",
                schema: "links",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EnvironmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ApplicationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Name = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Owner = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    StartUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    EndUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    TagsJson = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    GoalsJson = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    DefaultUtmJson = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    UpdatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedBy = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Campaigns", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "EnterprisePolicies",
                schema: "links",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EnvironmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Name = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    ServiceEnabled = table.Column<bool>(type: "bit", nullable: false),
                    DefaultDomainId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DefaultExpirationDays = table.Column<int>(type: "int", nullable: true),
                    MaxActiveLinks = table.Column<int>(type: "int", nullable: true),
                    MaxLinksPerMinute = table.Column<int>(type: "int", nullable: true),
                    MaxCustomDomains = table.Column<int>(type: "int", nullable: true),
                    MaxBulkImportRows = table.Column<int>(type: "int", nullable: true),
                    ApiRequestsPerMinute = table.Column<int>(type: "int", nullable: true),
                    QrGenerationsPerMonth = table.Column<int>(type: "int", nullable: true),
                    AnalyticsExportsPerMonth = table.Column<int>(type: "int", nullable: true),
                    MaxWebhooks = table.Column<int>(type: "int", nullable: true),
                    MaxDestinationsPerLink = table.Column<int>(type: "int", nullable: true),
                    MaxRulesPerLink = table.Column<int>(type: "int", nullable: true),
                    MaxLinkLifetimeDays = table.Column<int>(type: "int", nullable: true),
                    AllowedDestinationDomainsJson = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    BlockedDestinationDomainsJson = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    AllowedRedirectStatusCodesJson = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: false),
                    AllowedFeaturesJson = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    AnalyticsEventsPerDay = table.Column<long>(type: "bigint", nullable: true),
                    AnalyticsRetentionDays = table.Column<int>(type: "int", nullable: true),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    UpdatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedBy = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EnterprisePolicies", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "EventInbox",
                schema: "links",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EnvironmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EventId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Handler = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    ProcessedUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EventInbox", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "GoalConversions",
                schema: "links",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EnvironmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LinkId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CampaignId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ExperimentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    VariantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    GoalType = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    VisitorKeyHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    ExternalConversionId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    Value = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    AttributionModel = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    IsLate = table.Column<bool>(type: "bit", nullable: false),
                    AttributedClickEventId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OccurredUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ReceivedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IdempotencyKey = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GoalConversions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "NotificationRules",
                schema: "links",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EnvironmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Name = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    EventType = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    Channel = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    Severity = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    RecipientRefsJson = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    TemplateRef = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    Enabled = table.Column<bool>(type: "bit", nullable: false),
                    DedupWindowSeconds = table.Column<int>(type: "int", nullable: false),
                    CooldownSeconds = table.Column<int>(type: "int", nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    UpdatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedBy = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NotificationRules", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Notifications",
                schema: "links",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EnvironmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RuleId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    EventId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Channel = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    Severity = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    RecipientRef = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    TemplateRef = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    Subject = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    BodySummary = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    DedupKey = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    Deduplicated = table.Column<bool>(type: "bit", nullable: false),
                    Provider = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    ProviderMessageId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    Attempts = table.Column<int>(type: "int", nullable: false),
                    MaxAttempts = table.Column<int>(type: "int", nullable: false),
                    LastError = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: true),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    NextAttemptUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    SentUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Notifications", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "QuotaCounters",
                schema: "links",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EnvironmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CounterType = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    PeriodStartUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Value = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QuotaCounters", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ScheduledReportRuns",
                schema: "links",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ReportId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EnvironmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    RowCount = table.Column<int>(type: "int", nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    FileName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    Content = table.Column<byte[]>(type: "varbinary(max)", nullable: false),
                    ContentBytes = table.Column<int>(type: "int", nullable: false),
                    Error = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: true),
                    TriggeredBy = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    StartedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CompletedUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ScheduledReportRuns", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ScheduledReports",
                schema: "links",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EnvironmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Name = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    Frequency = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    TimeZone = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Scope = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    ScopeEntityId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Format = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                    Channel = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    RecipientRefsJson = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    Enabled = table.Column<bool>(type: "bit", nullable: false),
                    Paused = table.Column<bool>(type: "bit", nullable: false),
                    NextRunUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastRunUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastStatus = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    LastError = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: true),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    UpdatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedBy = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ScheduledReports", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "WebhookDeliveries",
                schema: "links",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EnvironmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    SubscriptionId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EventId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EventType = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    Payload = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    Attempts = table.Column<int>(type: "int", nullable: false),
                    MaxAttempts = table.Column<int>(type: "int", nullable: false),
                    LastStatusCode = table.Column<int>(type: "int", nullable: true),
                    LastError = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: true),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    LastAttemptUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    NextAttemptUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeliveredUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ReplayOfDeliveryId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ConsecutiveFailures = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WebhookDeliveries", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "WebhookSubscriptions",
                schema: "links",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EnvironmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ApplicationId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Name = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    Url = table.Column<string>(type: "nvarchar(2048)", maxLength: 2048, nullable: false),
                    EventTypesJson = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    SecretProtected = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    AllowPrivateNetwork = table.Column<bool>(type: "bit", nullable: false),
                    AllowedPrivateHostsJson = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    MaxAttempts = table.Column<int>(type: "int", nullable: false),
                    TimeoutSeconds = table.Column<int>(type: "int", nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    UpdatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedBy = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    SecretLastRotatedUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WebhookSubscriptions", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ApiConsumers_EnvironmentId_TenantId_IsActive",
                schema: "links",
                table: "ApiConsumers",
                columns: new[] { "EnvironmentId", "TenantId", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_ApiConsumers_KeyPrefix",
                schema: "links",
                table: "ApiConsumers",
                column: "KeyPrefix",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ApiConsumerUsage_ConsumerId_HourUtc",
                schema: "links",
                table: "ApiConsumerUsage",
                columns: new[] { "ConsumerId", "HourUtc" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ApiConsumerUsage_EnvironmentId_HourUtc",
                schema: "links",
                table: "ApiConsumerUsage",
                columns: new[] { "EnvironmentId", "HourUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Applications_EnvironmentId_ExternalKey",
                schema: "links",
                table: "Applications",
                columns: new[] { "EnvironmentId", "ExternalKey" });

            migrationBuilder.CreateIndex(
                name: "IX_Applications_EnvironmentId_TenantId_Name",
                schema: "links",
                table: "Applications",
                columns: new[] { "EnvironmentId", "TenantId", "Name" });

            migrationBuilder.CreateIndex(
                name: "IX_Campaigns_EnvironmentId_Name",
                schema: "links",
                table: "Campaigns",
                columns: new[] { "EnvironmentId", "Name" });

            migrationBuilder.CreateIndex(
                name: "IX_Campaigns_EnvironmentId_TenantId_Status",
                schema: "links",
                table: "Campaigns",
                columns: new[] { "EnvironmentId", "TenantId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_EnterprisePolicies_EnvironmentId_TenantId",
                schema: "links",
                table: "EnterprisePolicies",
                columns: new[] { "EnvironmentId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_EventInbox_EnvironmentId_EventId_Handler",
                schema: "links",
                table: "EventInbox",
                columns: new[] { "EnvironmentId", "EventId", "Handler" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_GoalConversions_CampaignId_OccurredUtc",
                schema: "links",
                table: "GoalConversions",
                columns: new[] { "CampaignId", "OccurredUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_GoalConversions_EnvironmentId_ExternalConversionId",
                schema: "links",
                table: "GoalConversions",
                columns: new[] { "EnvironmentId", "ExternalConversionId" });

            migrationBuilder.CreateIndex(
                name: "IX_GoalConversions_EnvironmentId_IdempotencyKey",
                schema: "links",
                table: "GoalConversions",
                columns: new[] { "EnvironmentId", "IdempotencyKey" });

            migrationBuilder.CreateIndex(
                name: "IX_GoalConversions_LinkId_OccurredUtc",
                schema: "links",
                table: "GoalConversions",
                columns: new[] { "LinkId", "OccurredUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_NotificationRules_EnvironmentId_EventType_Enabled",
                schema: "links",
                table: "NotificationRules",
                columns: new[] { "EnvironmentId", "EventType", "Enabled" });

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_EnvironmentId_CreatedUtc",
                schema: "links",
                table: "Notifications",
                columns: new[] { "EnvironmentId", "CreatedUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_EnvironmentId_DedupKey",
                schema: "links",
                table: "Notifications",
                columns: new[] { "EnvironmentId", "DedupKey" });

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_Status_NextAttemptUtc",
                schema: "links",
                table: "Notifications",
                columns: new[] { "Status", "NextAttemptUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_QuotaCounters_EnvironmentId_TenantId_CounterType_PeriodStartUtc",
                schema: "links",
                table: "QuotaCounters",
                columns: new[] { "EnvironmentId", "TenantId", "CounterType", "PeriodStartUtc" },
                unique: true,
                filter: "[TenantId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ScheduledReportRuns_ReportId_StartedUtc",
                schema: "links",
                table: "ScheduledReportRuns",
                columns: new[] { "ReportId", "StartedUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ScheduledReports_Enabled_Paused_NextRunUtc",
                schema: "links",
                table: "ScheduledReports",
                columns: new[] { "Enabled", "Paused", "NextRunUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ScheduledReports_EnvironmentId_TenantId",
                schema: "links",
                table: "ScheduledReports",
                columns: new[] { "EnvironmentId", "TenantId" });

            migrationBuilder.CreateIndex(
                name: "IX_WebhookDeliveries_EnvironmentId_CreatedUtc",
                schema: "links",
                table: "WebhookDeliveries",
                columns: new[] { "EnvironmentId", "CreatedUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_WebhookDeliveries_Status_NextAttemptUtc",
                schema: "links",
                table: "WebhookDeliveries",
                columns: new[] { "Status", "NextAttemptUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_WebhookDeliveries_SubscriptionId_EventId",
                schema: "links",
                table: "WebhookDeliveries",
                columns: new[] { "SubscriptionId", "EventId" });

            migrationBuilder.CreateIndex(
                name: "IX_WebhookSubscriptions_EnvironmentId_TenantId_Status",
                schema: "links",
                table: "WebhookSubscriptions",
                columns: new[] { "EnvironmentId", "TenantId", "Status" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ApiConsumers",
                schema: "links");

            migrationBuilder.DropTable(
                name: "ApiConsumerUsage",
                schema: "links");

            migrationBuilder.DropTable(
                name: "Applications",
                schema: "links");

            migrationBuilder.DropTable(
                name: "Campaigns",
                schema: "links");

            migrationBuilder.DropTable(
                name: "EnterprisePolicies",
                schema: "links");

            migrationBuilder.DropTable(
                name: "EventInbox",
                schema: "links");

            migrationBuilder.DropTable(
                name: "GoalConversions",
                schema: "links");

            migrationBuilder.DropTable(
                name: "NotificationRules",
                schema: "links");

            migrationBuilder.DropTable(
                name: "Notifications",
                schema: "links");

            migrationBuilder.DropTable(
                name: "QuotaCounters",
                schema: "links");

            migrationBuilder.DropTable(
                name: "ScheduledReportRuns",
                schema: "links");

            migrationBuilder.DropTable(
                name: "ScheduledReports",
                schema: "links");

            migrationBuilder.DropTable(
                name: "WebhookDeliveries",
                schema: "links");

            migrationBuilder.DropTable(
                name: "WebhookSubscriptions",
                schema: "links");

            migrationBuilder.DropColumn(
                name: "ApplicationId",
                schema: "links",
                table: "Links");

            migrationBuilder.DropColumn(
                name: "ArchivedUtc",
                schema: "links",
                table: "Links");

            migrationBuilder.DropColumn(
                name: "Owner",
                schema: "links",
                table: "Links");
        }
    }
}
