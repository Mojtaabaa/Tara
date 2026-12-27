using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TARA.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class L2_LinkAdvancedFeatures : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AccessPolicyJson",
                schema: "links",
                table: "Links",
                type: "nvarchar(max)",
                maxLength: 8000,
                nullable: false,
                defaultValue: "{}");

            migrationBuilder.AddColumn<string>(
                name: "PasswordHash",
                schema: "links",
                table: "Links",
                type: "nvarchar(512)",
                maxLength: 512,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "PasswordUpdatedUtc",
                schema: "links",
                table: "Links",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "RateLimitDistributed",
                schema: "links",
                table: "Links",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "RateLimitFailOpen",
                schema: "links",
                table: "Links",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "RateLimitPerMinute",
                schema: "links",
                table: "Links",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "UsageLimit",
                schema: "links",
                table: "Links",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "UsedCount",
                schema: "links",
                table: "Links",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "AnalyticsAggregateRetentionMonths",
                schema: "links",
                table: "EnvironmentSettings",
                type: "int",
                nullable: false,
                defaultValue: 24);

            migrationBuilder.Sql(
                "UPDATE [links].[EnvironmentSettings] SET [AnalyticsAggregateRetentionMonths] = 24 WHERE [AnalyticsAggregateRetentionMonths] <= 0;");

            migrationBuilder.AddColumn<string>(
                name: "Browser",
                schema: "links",
                table: "ClickEvents",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CountryCode",
                schema: "links",
                table: "ClickEvents",
                type: "nvarchar(8)",
                maxLength: 8,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DeviceType",
                schema: "links",
                table: "ClickEvents",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OperatingSystem",
                schema: "links",
                table: "ClickEvents",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "UtmCampaign",
                schema: "links",
                table: "ClickEvents",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "UtmContent",
                schema: "links",
                table: "ClickEvents",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "UtmMedium",
                schema: "links",
                table: "ClickEvents",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "UtmSource",
                schema: "links",
                table: "ClickEvents",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "UtmTerm",
                schema: "links",
                table: "ClickEvents",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AnalyticsDeadLetters",
                schema: "links",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Source = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    PayloadJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Attempts = table.Column<int>(type: "int", nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ProcessedUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AnalyticsDeadLetters", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AnalyticsRollupStates",
                schema: "links",
                columns: table => new
                {
                    EnvironmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LastRollupHourUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AnalyticsRollupStates", x => x.EnvironmentId);
                });

            migrationBuilder.CreateTable(
                name: "DailyStatistics",
                schema: "links",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EnvironmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DomainId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LinkId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DayUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Clicks = table.Column<long>(type: "bigint", nullable: false),
                    Errors = table.Column<long>(type: "bigint", nullable: false),
                    UniqueVisitorsApprox = table.Column<long>(type: "bigint", nullable: false),
                    ResolutionCount = table.Column<long>(type: "bigint", nullable: false),
                    ResolutionAvgMs = table.Column<double>(type: "float", nullable: false),
                    P95ResolutionMs = table.Column<double>(type: "float", nullable: false),
                    P99ResolutionMs = table.Column<double>(type: "float", nullable: false),
                    UpdatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DailyStatistics", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "DimensionStatistics",
                schema: "links",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EnvironmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DomainId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LinkId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BucketStartUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Granularity = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    DimensionType = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    DimensionValue = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    Clicks = table.Column<long>(type: "bigint", nullable: false),
                    UniqueVisitorsApprox = table.Column<long>(type: "bigint", nullable: false),
                    UpdatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DimensionStatistics", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "HourlyStatistics",
                schema: "links",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EnvironmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DomainId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LinkId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    HourUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Clicks = table.Column<long>(type: "bigint", nullable: false),
                    Errors = table.Column<long>(type: "bigint", nullable: false),
                    UniqueVisitorsApprox = table.Column<long>(type: "bigint", nullable: false),
                    ResolutionCount = table.Column<long>(type: "bigint", nullable: false),
                    ResolutionAvgMs = table.Column<double>(type: "float", nullable: false),
                    P95ResolutionMs = table.Column<double>(type: "float", nullable: false),
                    P99ResolutionMs = table.Column<double>(type: "float", nullable: false),
                    UpdatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HourlyStatistics", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Jobs",
                schema: "links",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EnvironmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    JobType = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    FileName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    Format = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: true),
                    DuplicatePolicy = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: true),
                    Payload = table.Column<byte[]>(type: "varbinary(max)", nullable: true),
                    Total = table.Column<int>(type: "int", nullable: false),
                    Processed = table.Column<int>(type: "int", nullable: false),
                    Succeeded = table.Column<int>(type: "int", nullable: false),
                    Failed = table.Column<int>(type: "int", nullable: false),
                    CancelRequested = table.Column<bool>(type: "bit", nullable: false),
                    ErrorReportJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ErrorMessage = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    ResultContent = table.Column<byte[]>(type: "varbinary(max)", nullable: true),
                    ResultFileName = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    ResultContentType = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    StartedUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CompletedUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ExpiresUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Jobs", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "QrTemplates",
                schema: "links",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EnvironmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Name = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    NameNormalized = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    OptionsJson = table.Column<string>(type: "nvarchar(max)", maxLength: 8000, nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    UpdatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedBy = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QrTemplates", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "UsageConsumptions",
                schema: "links",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EnvironmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LinkId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ConsumptionKey = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    ConsumedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ClientKeyHash = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UsageConsumptions", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ClickEvents_EnvironmentId_ReceivedUtc",
                schema: "links",
                table: "ClickEvents",
                columns: new[] { "EnvironmentId", "ReceivedUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_AnalyticsDeadLetters_ProcessedUtc_CreatedUtc",
                schema: "links",
                table: "AnalyticsDeadLetters",
                columns: new[] { "ProcessedUtc", "CreatedUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_DailyStatistics_EnvironmentId_DayUtc",
                schema: "links",
                table: "DailyStatistics",
                columns: new[] { "EnvironmentId", "DayUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_DailyStatistics_EnvironmentId_LinkId_DayUtc",
                schema: "links",
                table: "DailyStatistics",
                columns: new[] { "EnvironmentId", "LinkId", "DayUtc" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DimensionStatistics_EnvironmentId_BucketStartUtc_Granularity",
                schema: "links",
                table: "DimensionStatistics",
                columns: new[] { "EnvironmentId", "BucketStartUtc", "Granularity" });

            migrationBuilder.CreateIndex(
                name: "IX_LinkDimensionStatistics_BucketLookup",
                schema: "links",
                table: "DimensionStatistics",
                columns: new[] { "EnvironmentId", "LinkId", "BucketStartUtc", "DimensionType", "DimensionValue" });

            migrationBuilder.CreateIndex(
                name: "IX_HourlyStatistics_EnvironmentId_HourUtc",
                schema: "links",
                table: "HourlyStatistics",
                columns: new[] { "EnvironmentId", "HourUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_HourlyStatistics_EnvironmentId_LinkId_HourUtc",
                schema: "links",
                table: "HourlyStatistics",
                columns: new[] { "EnvironmentId", "LinkId", "HourUtc" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Jobs_EnvironmentId_Status_CreatedUtc",
                schema: "links",
                table: "Jobs",
                columns: new[] { "EnvironmentId", "Status", "CreatedUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Jobs_ExpiresUtc",
                schema: "links",
                table: "Jobs",
                column: "ExpiresUtc");

            migrationBuilder.CreateIndex(
                name: "IX_QrTemplates_EnvironmentId_TenantId_NameNormalized",
                schema: "links",
                table: "QrTemplates",
                columns: new[] { "EnvironmentId", "TenantId", "NameNormalized" },
                unique: true,
                filter: "[TenantId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_UsageConsumptions_EnvironmentId_ConsumptionKey",
                schema: "links",
                table: "UsageConsumptions",
                columns: new[] { "EnvironmentId", "ConsumptionKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_UsageConsumptions_LinkId_ConsumedUtc",
                schema: "links",
                table: "UsageConsumptions",
                columns: new[] { "LinkId", "ConsumedUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AnalyticsDeadLetters",
                schema: "links");

            migrationBuilder.DropTable(
                name: "AnalyticsRollupStates",
                schema: "links");

            migrationBuilder.DropTable(
                name: "DailyStatistics",
                schema: "links");

            migrationBuilder.DropTable(
                name: "DimensionStatistics",
                schema: "links");

            migrationBuilder.DropTable(
                name: "HourlyStatistics",
                schema: "links");

            migrationBuilder.DropTable(
                name: "Jobs",
                schema: "links");

            migrationBuilder.DropTable(
                name: "QrTemplates",
                schema: "links");

            migrationBuilder.DropTable(
                name: "UsageConsumptions",
                schema: "links");

            migrationBuilder.DropIndex(
                name: "IX_ClickEvents_EnvironmentId_ReceivedUtc",
                schema: "links",
                table: "ClickEvents");

            migrationBuilder.DropColumn(
                name: "AccessPolicyJson",
                schema: "links",
                table: "Links");

            migrationBuilder.DropColumn(
                name: "PasswordHash",
                schema: "links",
                table: "Links");

            migrationBuilder.DropColumn(
                name: "PasswordUpdatedUtc",
                schema: "links",
                table: "Links");

            migrationBuilder.DropColumn(
                name: "RateLimitDistributed",
                schema: "links",
                table: "Links");

            migrationBuilder.DropColumn(
                name: "RateLimitFailOpen",
                schema: "links",
                table: "Links");

            migrationBuilder.DropColumn(
                name: "RateLimitPerMinute",
                schema: "links",
                table: "Links");

            migrationBuilder.DropColumn(
                name: "UsageLimit",
                schema: "links",
                table: "Links");

            migrationBuilder.DropColumn(
                name: "UsedCount",
                schema: "links",
                table: "Links");

            migrationBuilder.DropColumn(
                name: "AnalyticsAggregateRetentionMonths",
                schema: "links",
                table: "EnvironmentSettings");

            migrationBuilder.DropColumn(
                name: "Browser",
                schema: "links",
                table: "ClickEvents");

            migrationBuilder.DropColumn(
                name: "CountryCode",
                schema: "links",
                table: "ClickEvents");

            migrationBuilder.DropColumn(
                name: "DeviceType",
                schema: "links",
                table: "ClickEvents");

            migrationBuilder.DropColumn(
                name: "OperatingSystem",
                schema: "links",
                table: "ClickEvents");

            migrationBuilder.DropColumn(
                name: "UtmCampaign",
                schema: "links",
                table: "ClickEvents");

            migrationBuilder.DropColumn(
                name: "UtmContent",
                schema: "links",
                table: "ClickEvents");

            migrationBuilder.DropColumn(
                name: "UtmMedium",
                schema: "links",
                table: "ClickEvents");

            migrationBuilder.DropColumn(
                name: "UtmSource",
                schema: "links",
                table: "ClickEvents");

            migrationBuilder.DropColumn(
                name: "UtmTerm",
                schema: "links",
                table: "ClickEvents");
        }
    }
}
