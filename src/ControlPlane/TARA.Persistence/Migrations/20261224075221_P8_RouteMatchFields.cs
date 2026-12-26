using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TARA.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class P8_RouteMatchFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "MatchHostsJson",
                schema: "config",
                table: "Routes",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "MatchPath",
                schema: "config",
                table: "Routes",
                type: "nvarchar(512)",
                maxLength: 512,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "Order",
                schema: "config",
                table: "Routes",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "TransformsJson",
                schema: "config",
                table: "Routes",
                type: "nvarchar(max)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "MatchHostsJson",
                schema: "config",
                table: "Routes");

            migrationBuilder.DropColumn(
                name: "MatchPath",
                schema: "config",
                table: "Routes");

            migrationBuilder.DropColumn(
                name: "Order",
                schema: "config",
                table: "Routes");

            migrationBuilder.DropColumn(
                name: "TransformsJson",
                schema: "config",
                table: "Routes");
        }
    }
}
