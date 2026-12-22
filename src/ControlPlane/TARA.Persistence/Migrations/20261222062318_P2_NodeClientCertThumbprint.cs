using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TARA.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class P2_NodeClientCertThumbprint : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ClientCertificateThumbprint",
                schema: "ops",
                table: "ProxyNodes",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_ProxyNodes_ClientCertificateThumbprint",
                schema: "ops",
                table: "ProxyNodes",
                column: "ClientCertificateThumbprint",
                unique: true,
                filter: "[ClientCertificateThumbprint] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ProxyNodes_ClientCertificateThumbprint",
                schema: "ops",
                table: "ProxyNodes");

            migrationBuilder.DropColumn(
                name: "ClientCertificateThumbprint",
                schema: "ops",
                table: "ProxyNodes");
        }
    }
}
