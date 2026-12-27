using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TARA.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class L2_LinkModeration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsQuarantined",
                schema: "links",
                table: "Links",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "QuarantinedBy",
                schema: "links",
                table: "Links",
                type: "nvarchar(128)",
                maxLength: 128,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "QuarantinedReason",
                schema: "links",
                table: "Links",
                type: "nvarchar(512)",
                maxLength: 512,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "QuarantinedUtc",
                schema: "links",
                table: "Links",
                type: "datetime2",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "AbuseReports",
                schema: "links",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EnvironmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LinkId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ReportedUrl = table.Column<string>(type: "nvarchar(2048)", maxLength: 2048, nullable: true),
                    Category = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Message = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    ResolutionNote = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ReviewedUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ReviewedBy = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    ReportedBy = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AbuseReports", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "BlocklistEntries",
                schema: "links",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EnvironmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Kind = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    Pattern = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: false),
                    PatternNormalized = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: false),
                    Reason = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: true),
                    Enabled = table.Column<bool>(type: "bit", nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BlocklistEntries", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AbuseReports_EnvironmentId_Status_CreatedUtc",
                schema: "links",
                table: "AbuseReports",
                columns: new[] { "EnvironmentId", "Status", "CreatedUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_BlocklistEntries_EnvironmentId_PatternNormalized_Kind",
                schema: "links",
                table: "BlocklistEntries",
                columns: new[] { "EnvironmentId", "PatternNormalized", "Kind" });

            migrationBuilder.CreateIndex(
                name: "IX_BlocklistEntries_EnvironmentId_TenantId_Enabled",
                schema: "links",
                table: "BlocklistEntries",
                columns: new[] { "EnvironmentId", "TenantId", "Enabled" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AbuseReports",
                schema: "links");

            migrationBuilder.DropTable(
                name: "BlocklistEntries",
                schema: "links");

            migrationBuilder.DropColumn(
                name: "IsQuarantined",
                schema: "links",
                table: "Links");

            migrationBuilder.DropColumn(
                name: "QuarantinedBy",
                schema: "links",
                table: "Links");

            migrationBuilder.DropColumn(
                name: "QuarantinedReason",
                schema: "links",
                table: "Links");

            migrationBuilder.DropColumn(
                name: "QuarantinedUtc",
                schema: "links",
                table: "Links");
        }
    }
}
