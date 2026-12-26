using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TARA.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class P9_AnalyticsRollups : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AnalyticsRollups",
                schema: "ops",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EnvironmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BucketStartUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RequestCount = table.Column<long>(type: "bigint", nullable: false),
                    ServerErrorCount = table.Column<long>(type: "bigint", nullable: false),
                    AvailabilityPercent = table.Column<double>(type: "float", nullable: false),
                    LatencyP50Ms = table.Column<double>(type: "float", nullable: false),
                    LatencyP95Ms = table.Column<double>(type: "float", nullable: false),
                    LatencyP99Ms = table.Column<double>(type: "float", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AnalyticsRollups", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AnalyticsRollups_Environments_EnvironmentId",
                        column: x => x.EnvironmentId,
                        principalSchema: "config",
                        principalTable: "Environments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AnalyticsRollups_EnvironmentId_BucketStartUtc",
                schema: "ops",
                table: "AnalyticsRollups",
                columns: new[] { "EnvironmentId", "BucketStartUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AnalyticsRollups",
                schema: "ops");
        }
    }
}
