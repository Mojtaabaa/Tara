using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TARA.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RC_DistributedCoordination : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_WebhookDeliveries_SubscriptionId_EventId",
                schema: "links",
                table: "WebhookDeliveries");

            migrationBuilder.AddColumn<Guid>(
                name: "ClaimToken",
                schema: "links",
                table: "WebhookDeliveries",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ClaimedBy",
                schema: "links",
                table: "WebhookDeliveries",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ClaimedUntilUtc",
                schema: "links",
                table: "WebhookDeliveries",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ClaimToken",
                schema: "links",
                table: "ScheduledReports",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ClaimedBy",
                schema: "links",
                table: "ScheduledReports",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ClaimedUntilUtc",
                schema: "links",
                table: "ScheduledReports",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ClaimToken",
                schema: "integrations",
                table: "Outbox",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ClaimedBy",
                schema: "integrations",
                table: "Outbox",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ClaimedUntilUtc",
                schema: "integrations",
                table: "Outbox",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ClaimToken",
                schema: "links",
                table: "Notifications",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ClaimedBy",
                schema: "links",
                table: "Notifications",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ClaimedUntilUtc",
                schema: "links",
                table: "Notifications",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ClaimToken",
                schema: "links",
                table: "Jobs",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ClaimedBy",
                schema: "links",
                table: "Jobs",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ClaimedUntilUtc",
                schema: "links",
                table: "Jobs",
                type: "datetime2",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "WorkerLeases",
                schema: "links",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    WorkerName = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    ResourceKey = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    OwnerId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    LeaseToken = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AcquiredUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RenewedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ExpiresUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WorkerLeases", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_WebhookDeliveries_SubscriptionId_EventId",
                schema: "links",
                table: "WebhookDeliveries",
                columns: new[] { "SubscriptionId", "EventId" },
                unique: true,
                filter: "[ReplayOfDeliveryId] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Outbox_SentUtc_NextAttemptUtc",
                schema: "integrations",
                table: "Outbox",
                columns: new[] { "SentUtc", "NextAttemptUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_WorkerLeases_ExpiresUtc",
                schema: "links",
                table: "WorkerLeases",
                column: "ExpiresUtc");

            migrationBuilder.CreateIndex(
                name: "IX_WorkerLeases_WorkerName_ResourceKey",
                schema: "links",
                table: "WorkerLeases",
                columns: new[] { "WorkerName", "ResourceKey" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "WorkerLeases",
                schema: "links");

            migrationBuilder.DropIndex(
                name: "IX_WebhookDeliveries_SubscriptionId_EventId",
                schema: "links",
                table: "WebhookDeliveries");

            migrationBuilder.DropIndex(
                name: "IX_Outbox_SentUtc_NextAttemptUtc",
                schema: "integrations",
                table: "Outbox");

            migrationBuilder.DropColumn(
                name: "ClaimToken",
                schema: "links",
                table: "WebhookDeliveries");

            migrationBuilder.DropColumn(
                name: "ClaimedBy",
                schema: "links",
                table: "WebhookDeliveries");

            migrationBuilder.DropColumn(
                name: "ClaimedUntilUtc",
                schema: "links",
                table: "WebhookDeliveries");

            migrationBuilder.DropColumn(
                name: "ClaimToken",
                schema: "links",
                table: "ScheduledReports");

            migrationBuilder.DropColumn(
                name: "ClaimedBy",
                schema: "links",
                table: "ScheduledReports");

            migrationBuilder.DropColumn(
                name: "ClaimedUntilUtc",
                schema: "links",
                table: "ScheduledReports");

            migrationBuilder.DropColumn(
                name: "ClaimToken",
                schema: "integrations",
                table: "Outbox");

            migrationBuilder.DropColumn(
                name: "ClaimedBy",
                schema: "integrations",
                table: "Outbox");

            migrationBuilder.DropColumn(
                name: "ClaimedUntilUtc",
                schema: "integrations",
                table: "Outbox");

            migrationBuilder.DropColumn(
                name: "ClaimToken",
                schema: "links",
                table: "Notifications");

            migrationBuilder.DropColumn(
                name: "ClaimedBy",
                schema: "links",
                table: "Notifications");

            migrationBuilder.DropColumn(
                name: "ClaimedUntilUtc",
                schema: "links",
                table: "Notifications");

            migrationBuilder.DropColumn(
                name: "ClaimToken",
                schema: "links",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "ClaimedBy",
                schema: "links",
                table: "Jobs");

            migrationBuilder.DropColumn(
                name: "ClaimedUntilUtc",
                schema: "links",
                table: "Jobs");

            migrationBuilder.CreateIndex(
                name: "IX_WebhookDeliveries_SubscriptionId_EventId",
                schema: "links",
                table: "WebhookDeliveries",
                columns: new[] { "SubscriptionId", "EventId" });
        }
    }
}
