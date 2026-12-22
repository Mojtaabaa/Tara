using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TARA.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class P5_Intelligence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "intelligence");

            migrationBuilder.CreateTable(
                name: "IntelligenceOverrides",
                schema: "intelligence",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EnvironmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClusterId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    DestinationId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Weight = table.Column<int>(type: "int", nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ExpiresUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IntelligenceOverrides", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "IntelligenceSettings",
                schema: "intelligence",
                columns: table => new
                {
                    EnvironmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AdaptiveEnabled = table.Column<bool>(type: "bit", nullable: false),
                    ShadowMode = table.Column<bool>(type: "bit", nullable: false),
                    KillSwitchActive = table.Column<bool>(type: "bit", nullable: false),
                    ResourceRoutingEnabled = table.Column<bool>(type: "bit", nullable: false),
                    MinWeight = table.Column<int>(type: "int", nullable: false),
                    MaxWeight = table.Column<int>(type: "int", nullable: false),
                    CooldownSeconds = table.Column<int>(type: "int", nullable: false),
                    MetricStaleSeconds = table.Column<int>(type: "int", nullable: false),
                    AnomalyZScoreThreshold = table.Column<double>(type: "float", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IntelligenceSettings", x => x.EnvironmentId);
                    table.ForeignKey(
                        name: "FK_IntelligenceSettings_Environments_EnvironmentId",
                        column: x => x.EnvironmentId,
                        principalSchema: "config",
                        principalTable: "Environments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "RemedialActions",
                schema: "intelligence",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EnvironmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ActionType = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    TargetId = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    PayloadJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Status = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    RequestedBy = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    ApprovedBy = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ExecutedUtc = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RemedialActions", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_IntelligenceOverrides_EnvironmentId_ClusterId_DestinationId",
                schema: "intelligence",
                table: "IntelligenceOverrides",
                columns: new[] { "EnvironmentId", "ClusterId", "DestinationId" });

            migrationBuilder.CreateIndex(
                name: "IX_RemedialActions_EnvironmentId_CreatedUtc",
                schema: "intelligence",
                table: "RemedialActions",
                columns: new[] { "EnvironmentId", "CreatedUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "IntelligenceOverrides",
                schema: "intelligence");

            migrationBuilder.DropTable(
                name: "IntelligenceSettings",
                schema: "intelligence");

            migrationBuilder.DropTable(
                name: "RemedialActions",
                schema: "intelligence");
        }
    }
}
