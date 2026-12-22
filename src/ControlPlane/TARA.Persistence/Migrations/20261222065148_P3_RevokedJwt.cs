using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TARA.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class P3_RevokedJwt : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "RevokedJwts",
                schema: "gateway",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EnvironmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    JwtId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    TenantExternalKey = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    RevokedUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RevokedJwts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RevokedJwts_Environments_EnvironmentId",
                        column: x => x.EnvironmentId,
                        principalSchema: "config",
                        principalTable: "Environments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_RevokedJwts_EnvironmentId_JwtId",
                schema: "gateway",
                table: "RevokedJwts",
                columns: new[] { "EnvironmentId", "JwtId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RevokedJwts",
                schema: "gateway");
        }
    }
}
