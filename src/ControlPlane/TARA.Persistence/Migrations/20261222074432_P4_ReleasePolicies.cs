using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TARA.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class P4_ReleasePolicies : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "deployment");

            migrationBuilder.CreateTable(
                name: "ReleasePolicies",
                schema: "deployment",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EnvironmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    RouteId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    CanaryClusterId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    CanaryWeightPercent = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReleasePolicies", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ReleasePolicies_Environments_EnvironmentId",
                        column: x => x.EnvironmentId,
                        principalSchema: "config",
                        principalTable: "Environments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ReleasePolicies_EnvironmentId_RouteId",
                schema: "deployment",
                table: "ReleasePolicies",
                columns: new[] { "EnvironmentId", "RouteId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ReleasePolicies",
                schema: "deployment");
        }
    }
}
