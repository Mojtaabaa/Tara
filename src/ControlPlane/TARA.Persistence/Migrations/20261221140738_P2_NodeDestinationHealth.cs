using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TARA.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class P2_NodeDestinationHealth : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "NodeDestinationHealth",
                schema: "ops",
                columns: table => new
                {
                    NodeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ClusterId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    DestinationId = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    ObservedUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NodeDestinationHealth", x => new { x.NodeId, x.ClusterId, x.DestinationId });
                    table.ForeignKey(
                        name: "FK_NodeDestinationHealth_ProxyNodes_NodeId",
                        column: x => x.NodeId,
                        principalSchema: "ops",
                        principalTable: "ProxyNodes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_NodeDestinationHealth_ClusterId_DestinationId",
                schema: "ops",
                table: "NodeDestinationHealth",
                columns: new[] { "ClusterId", "DestinationId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "NodeDestinationHealth",
                schema: "ops");
        }
    }
}
