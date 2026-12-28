using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TARA.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class L3_SmartRouting : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ManualDestinationId",
                schema: "links",
                table: "Links",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RoutingAlgorithm",
                schema: "links",
                table: "Links",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<bool>(
                name: "RoutingHealthAware",
                schema: "links",
                table: "Links",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "RoutingRequireHealthy",
                schema: "links",
                table: "Links",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "Description",
                schema: "links",
                table: "Destinations",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "HealthCheckPolicyId",
                schema: "links",
                table: "Destinations",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsDefault",
                schema: "links",
                table: "Destinations",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsFallback",
                schema: "links",
                table: "Destinations",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "MetadataJson",
                schema: "links",
                table: "Destinations",
                type: "nvarchar(4000)",
                maxLength: 4000,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Name",
                schema: "links",
                table: "Destinations",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TagsJson",
                schema: "links",
                table: "Destinations",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "CorrelationId",
                schema: "links",
                table: "ClickEvents",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DecisionReason",
                schema: "links",
                table: "ClickEvents",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "DestinationId",
                schema: "links",
                table: "ClickEvents",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ExperimentId",
                schema: "links",
                table: "ClickEvents",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PolicyVersion",
                schema: "links",
                table: "ClickEvents",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "RuleId",
                schema: "links",
                table: "ClickEvents",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "VariantId",
                schema: "links",
                table: "ClickEvents",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ConversionEvents",
                schema: "links",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EnvironmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LinkId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ExperimentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    VariantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    EventName = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    VisitorKeyHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Value = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    IdempotencyKey = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    OccurredUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ReceivedUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConversionEvents", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "DestinationHealth",
                schema: "links",
                columns: table => new
                {
                    DestinationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    ConsecutiveFailures = table.Column<int>(type: "int", nullable: false),
                    ConsecutiveSuccesses = table.Column<int>(type: "int", nullable: false),
                    LastCheckedUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastSuccessUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastFailureUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    LastLatencyMs = table.Column<int>(type: "int", nullable: true),
                    LastError = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: true),
                    NextProbeUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    LastCheckManual = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DestinationHealth", x => x.DestinationId);
                });

            migrationBuilder.CreateTable(
                name: "DestinationHealthHistory",
                schema: "links",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DestinationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    PreviousStatus = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    CheckedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    LatencyMs = table.Column<int>(type: "int", nullable: true),
                    Error = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: true),
                    Source = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DestinationHealthHistory", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Experiments",
                schema: "links",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EnvironmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LinkId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Status = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    Metric = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    StartUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    EndUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    WinnerVariantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Salt = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    UpdatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedBy = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Experiments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Experiments_Links_LinkId",
                        column: x => x.LinkId,
                        principalSchema: "links",
                        principalTable: "Links",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "HealthCheckPolicies",
                schema: "links",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EnvironmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Name = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    Enabled = table.Column<bool>(type: "bit", nullable: false),
                    Method = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                    HealthCheckPath = table.Column<string>(type: "nvarchar(1024)", maxLength: 1024, nullable: true),
                    TimeoutMs = table.Column<int>(type: "int", nullable: false),
                    IntervalSeconds = table.Column<int>(type: "int", nullable: false),
                    ExpectedStatusCodesJson = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: false),
                    FailureThreshold = table.Column<int>(type: "int", nullable: false),
                    RecoveryThreshold = table.Column<int>(type: "int", nullable: false),
                    CooldownSeconds = table.Column<int>(type: "int", nullable: false),
                    MaxResponseSizeBytes = table.Column<int>(type: "int", nullable: false),
                    AllowPrivateNetwork = table.Column<bool>(type: "bit", nullable: false),
                    AllowedPrivateHostsJson = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    DegradedLatencyMs = table.Column<int>(type: "int", nullable: true),
                    FollowRedirects = table.Column<bool>(type: "bit", nullable: false),
                    MaxRedirects = table.Column<int>(type: "int", nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    UpdatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedBy = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HealthCheckPolicies", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "RoutingHistory",
                schema: "links",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EnvironmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LinkId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    EntityType = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    EntityId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Action = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Actor = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Summary = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RoutingHistory", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "RoutingRules",
                schema: "links",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EnvironmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LinkId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    Priority = table.Column<int>(type: "int", nullable: false),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false),
                    StartUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    EndUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ConditionsJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    TargetDestinationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    UpdatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedBy = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RoutingRules", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RoutingRules_Links_LinkId",
                        column: x => x.LinkId,
                        principalSchema: "links",
                        principalTable: "Links",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ExperimentVariants",
                schema: "links",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ExperimentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    DestinationId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Weight = table.Column<int>(type: "int", nullable: false),
                    IsControl = table.Column<bool>(type: "bit", nullable: false),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ExperimentVariants", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ExperimentVariants_Experiments_ExperimentId",
                        column: x => x.ExperimentId,
                        principalSchema: "links",
                        principalTable: "Experiments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ConversionEvents_EnvironmentId_IdempotencyKey",
                schema: "links",
                table: "ConversionEvents",
                columns: new[] { "EnvironmentId", "IdempotencyKey" });

            migrationBuilder.CreateIndex(
                name: "IX_ConversionEvents_ExperimentId_OccurredUtc",
                schema: "links",
                table: "ConversionEvents",
                columns: new[] { "ExperimentId", "OccurredUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_DestinationHealth_Status_NextProbeUtc",
                schema: "links",
                table: "DestinationHealth",
                columns: new[] { "Status", "NextProbeUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_DestinationHealthHistory_DestinationId_CheckedUtc",
                schema: "links",
                table: "DestinationHealthHistory",
                columns: new[] { "DestinationId", "CheckedUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Experiments_LinkId_Status",
                schema: "links",
                table: "Experiments",
                columns: new[] { "LinkId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_ExperimentVariants_ExperimentId_DestinationId",
                schema: "links",
                table: "ExperimentVariants",
                columns: new[] { "ExperimentId", "DestinationId" });

            migrationBuilder.CreateIndex(
                name: "IX_HealthCheckPolicies_EnvironmentId_Name",
                schema: "links",
                table: "HealthCheckPolicies",
                columns: new[] { "EnvironmentId", "Name" });

            migrationBuilder.CreateIndex(
                name: "IX_RoutingHistory_EnvironmentId_CreatedUtc",
                schema: "links",
                table: "RoutingHistory",
                columns: new[] { "EnvironmentId", "CreatedUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_RoutingHistory_LinkId_CreatedUtc",
                schema: "links",
                table: "RoutingHistory",
                columns: new[] { "LinkId", "CreatedUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_RoutingRules_EnvironmentId_LinkId",
                schema: "links",
                table: "RoutingRules",
                columns: new[] { "EnvironmentId", "LinkId" });

            migrationBuilder.CreateIndex(
                name: "IX_RoutingRules_LinkId_Priority",
                schema: "links",
                table: "RoutingRules",
                columns: new[] { "LinkId", "Priority" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ConversionEvents",
                schema: "links");

            migrationBuilder.DropTable(
                name: "DestinationHealth",
                schema: "links");

            migrationBuilder.DropTable(
                name: "DestinationHealthHistory",
                schema: "links");

            migrationBuilder.DropTable(
                name: "ExperimentVariants",
                schema: "links");

            migrationBuilder.DropTable(
                name: "HealthCheckPolicies",
                schema: "links");

            migrationBuilder.DropTable(
                name: "RoutingHistory",
                schema: "links");

            migrationBuilder.DropTable(
                name: "RoutingRules",
                schema: "links");

            migrationBuilder.DropTable(
                name: "Experiments",
                schema: "links");

            migrationBuilder.DropColumn(
                name: "ManualDestinationId",
                schema: "links",
                table: "Links");

            migrationBuilder.DropColumn(
                name: "RoutingAlgorithm",
                schema: "links",
                table: "Links");

            migrationBuilder.DropColumn(
                name: "RoutingHealthAware",
                schema: "links",
                table: "Links");

            migrationBuilder.DropColumn(
                name: "RoutingRequireHealthy",
                schema: "links",
                table: "Links");

            migrationBuilder.DropColumn(
                name: "Description",
                schema: "links",
                table: "Destinations");

            migrationBuilder.DropColumn(
                name: "HealthCheckPolicyId",
                schema: "links",
                table: "Destinations");

            migrationBuilder.DropColumn(
                name: "IsDefault",
                schema: "links",
                table: "Destinations");

            migrationBuilder.DropColumn(
                name: "IsFallback",
                schema: "links",
                table: "Destinations");

            migrationBuilder.DropColumn(
                name: "MetadataJson",
                schema: "links",
                table: "Destinations");

            migrationBuilder.DropColumn(
                name: "Name",
                schema: "links",
                table: "Destinations");

            migrationBuilder.DropColumn(
                name: "TagsJson",
                schema: "links",
                table: "Destinations");

            migrationBuilder.DropColumn(
                name: "CorrelationId",
                schema: "links",
                table: "ClickEvents");

            migrationBuilder.DropColumn(
                name: "DecisionReason",
                schema: "links",
                table: "ClickEvents");

            migrationBuilder.DropColumn(
                name: "DestinationId",
                schema: "links",
                table: "ClickEvents");

            migrationBuilder.DropColumn(
                name: "ExperimentId",
                schema: "links",
                table: "ClickEvents");

            migrationBuilder.DropColumn(
                name: "PolicyVersion",
                schema: "links",
                table: "ClickEvents");

            migrationBuilder.DropColumn(
                name: "RuleId",
                schema: "links",
                table: "ClickEvents");

            migrationBuilder.DropColumn(
                name: "VariantId",
                schema: "links",
                table: "ClickEvents");
        }
    }
}
