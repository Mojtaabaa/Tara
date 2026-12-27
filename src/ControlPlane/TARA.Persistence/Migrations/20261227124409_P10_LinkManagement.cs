using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TARA.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class P10_LinkManagement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "links");

            migrationBuilder.CreateTable(
                name: "Categories",
                schema: "links",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EnvironmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    NormalizedName = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: true),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    DeletedUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Categories", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Categories_Environments_EnvironmentId",
                        column: x => x.EnvironmentId,
                        principalSchema: "config",
                        principalTable: "Environments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ClickEvents",
                schema: "links",
                columns: table => new
                {
                    EventId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EnvironmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LinkId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DomainId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    OccurredUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ReceivedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Outcome = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    RedirectStatus = table.Column<int>(type: "int", nullable: true),
                    ResolutionMs = table.Column<int>(type: "int", nullable: false),
                    VisitorKey = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    ReferrerHost = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    IsBot = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ClickEvents", x => x.EventId);
                });

            migrationBuilder.CreateTable(
                name: "Domains",
                schema: "links",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EnvironmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Host = table.Column<string>(type: "nvarchar(253)", maxLength: 253, nullable: false),
                    IsDefault = table.Column<bool>(type: "bit", nullable: false),
                    IsDefaultForTenant = table.Column<bool>(type: "bit", nullable: false),
                    Enabled = table.Column<bool>(type: "bit", nullable: false),
                    VerificationStatus = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    VerificationMethod = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: true),
                    DnsStatus = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    LastDnsCheckedUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    HealthStatus = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    CertificateThumbprint = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    CertificateExpiresUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RedirectStatusCodeOverride = table.Column<int>(type: "int", nullable: true),
                    RateLimitPerMinute = table.Column<int>(type: "int", nullable: true),
                    DeletedUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    UpdatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedBy = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Domains", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Domains_Environments_EnvironmentId",
                        column: x => x.EnvironmentId,
                        principalSchema: "config",
                        principalTable: "Environments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Domains_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalSchema: "gateway",
                        principalTable: "Tenants",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "EnvironmentSettings",
                schema: "links",
                columns: table => new
                {
                    EnvironmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    SlugDefaultLength = table.Column<int>(type: "int", nullable: false),
                    SlugMinLength = table.Column<int>(type: "int", nullable: false),
                    SlugMaxLength = table.Column<int>(type: "int", nullable: false),
                    ReservedSlugsJson = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    DefaultRedirectStatus = table.Column<int>(type: "int", nullable: false),
                    ExpiredStatusCode = table.Column<int>(type: "int", nullable: false),
                    AnalyticsRawRetentionDays = table.Column<int>(type: "int", nullable: false),
                    RateLimitPerMinute = table.Column<int>(type: "int", nullable: false),
                    UpdatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EnvironmentSettings", x => x.EnvironmentId);
                    table.ForeignKey(
                        name: "FK_EnvironmentSettings_Environments_EnvironmentId",
                        column: x => x.EnvironmentId,
                        principalSchema: "config",
                        principalTable: "Environments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "IdempotencyKeys",
                schema: "links",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EnvironmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Scope = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    Key = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    RequestHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    StatusCode = table.Column<int>(type: "int", nullable: false),
                    ResponseJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ExpiresUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IdempotencyKeys", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Tags",
                schema: "links",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EnvironmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    NormalizedName = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Color = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: true),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Tags", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Tags_Environments_EnvironmentId",
                        column: x => x.EnvironmentId,
                        principalSchema: "config",
                        principalTable: "Environments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TenantPolicies",
                schema: "links",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EnvironmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ServiceEnabled = table.Column<bool>(type: "bit", nullable: false),
                    DefaultDomainId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    DefaultExpirationDays = table.Column<int>(type: "int", nullable: true),
                    MaxLinks = table.Column<int>(type: "int", nullable: true),
                    MaxLinksPerMinute = table.Column<int>(type: "int", nullable: true),
                    ApiRequestsPerMinute = table.Column<int>(type: "int", nullable: true),
                    AnalyticsEventsPerDay = table.Column<long>(type: "bigint", nullable: true),
                    AnalyticsRetentionDays = table.Column<int>(type: "int", nullable: true),
                    AllowedDestinationDomainsJson = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    AllowedPrivateCidrsJson = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    DefaultRedirectStatus = table.Column<int>(type: "int", nullable: true),
                    ReservedSlugsJson = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    BlockedDomainsJson = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: true),
                    UpdatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TenantPolicies", x => x.Id);
                    table.ForeignKey(
                        name: "FK_TenantPolicies_Environments_EnvironmentId",
                        column: x => x.EnvironmentId,
                        principalSchema: "config",
                        principalTable: "Environments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "DomainVerifications",
                schema: "links",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DomainId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Method = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    ChallengeToken = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    RecordName = table.Column<string>(type: "nvarchar(253)", maxLength: 253, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    AttemptedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    VerifiedUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    VerifiedBy = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    Evidence = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ExpiresUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DomainVerifications", x => x.Id);
                    table.ForeignKey(
                        name: "FK_DomainVerifications_Domains_DomainId",
                        column: x => x.DomainId,
                        principalSchema: "links",
                        principalTable: "Domains",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Links",
                schema: "links",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EnvironmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TenantId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DomainId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Slug = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    CategoryId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    CampaignId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    RedirectType = table.Column<int>(type: "int", nullable: false),
                    IsPermanent = table.Column<bool>(type: "bit", nullable: false),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false),
                    ValidFromUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ValidUntilUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    QueryPolicyJson = table.Column<string>(type: "nvarchar(max)", maxLength: 8000, nullable: false),
                    TotalClicks = table.Column<long>(type: "bigint", nullable: false),
                    LastAccessedUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    DeletedBy = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    UpdatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedBy = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Links", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Links_Categories_CategoryId",
                        column: x => x.CategoryId,
                        principalSchema: "links",
                        principalTable: "Categories",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Links_Domains_DomainId",
                        column: x => x.DomainId,
                        principalSchema: "links",
                        principalTable: "Domains",
                        principalColumn: "Id");
                    table.ForeignKey(
                        name: "FK_Links_Environments_EnvironmentId",
                        column: x => x.EnvironmentId,
                        principalSchema: "config",
                        principalTable: "Environments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Links_Tenants_TenantId",
                        column: x => x.TenantId,
                        principalSchema: "gateway",
                        principalTable: "Tenants",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateTable(
                name: "Destinations",
                schema: "links",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LinkId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Url = table.Column<string>(type: "nvarchar(2048)", maxLength: 2048, nullable: false),
                    Label = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    Priority = table.Column<int>(type: "int", nullable: false),
                    Weight = table.Column<int>(type: "int", nullable: false),
                    IsPrimary = table.Column<bool>(type: "bit", nullable: false),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false),
                    ValidFromUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ValidUntilUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    HealthPolicy = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: false),
                    UpdatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedBy = table.Column<string>(type: "nvarchar(128)", maxLength: 128, nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Destinations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Destinations_Links_LinkId",
                        column: x => x.LinkId,
                        principalSchema: "links",
                        principalTable: "Links",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "TagMappings",
                schema: "links",
                columns: table => new
                {
                    LinkId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TagId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TagMappings", x => new { x.LinkId, x.TagId });
                    table.ForeignKey(
                        name: "FK_TagMappings_Links_LinkId",
                        column: x => x.LinkId,
                        principalSchema: "links",
                        principalTable: "Links",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_TagMappings_Tags_TagId",
                        column: x => x.TagId,
                        principalSchema: "links",
                        principalTable: "Tags",
                        principalColumn: "Id");
                });

            migrationBuilder.CreateIndex(
                name: "UX_LinkCategories_ActiveName",
                schema: "links",
                table: "Categories",
                columns: new[] { "EnvironmentId", "TenantId", "NormalizedName" },
                unique: true,
                filter: "[DeletedUtc] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ClickEvents_EnvironmentId_OccurredUtc",
                schema: "links",
                table: "ClickEvents",
                columns: new[] { "EnvironmentId", "OccurredUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ClickEvents_LinkId_OccurredUtc",
                schema: "links",
                table: "ClickEvents",
                columns: new[] { "LinkId", "OccurredUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ClickEvents_TenantId_OccurredUtc",
                schema: "links",
                table: "ClickEvents",
                columns: new[] { "TenantId", "OccurredUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Destinations_LinkId_IsEnabled_Priority",
                schema: "links",
                table: "Destinations",
                columns: new[] { "LinkId", "IsEnabled", "Priority" });

            migrationBuilder.CreateIndex(
                name: "IX_Domains_Enabled_VerificationStatus",
                schema: "links",
                table: "Domains",
                columns: new[] { "Enabled", "VerificationStatus" });

            migrationBuilder.CreateIndex(
                name: "IX_Domains_EnvironmentId_TenantId_Enabled",
                schema: "links",
                table: "Domains",
                columns: new[] { "EnvironmentId", "TenantId", "Enabled" });

            migrationBuilder.CreateIndex(
                name: "IX_Domains_TenantId",
                schema: "links",
                table: "Domains",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "UX_LinkDomains_ActiveHost",
                schema: "links",
                table: "Domains",
                column: "Host",
                unique: true,
                filter: "[DeletedUtc] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_DomainVerifications_DomainId_Status_ExpiresUtc",
                schema: "links",
                table: "DomainVerifications",
                columns: new[] { "DomainId", "Status", "ExpiresUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_IdempotencyKeys_EnvironmentId_Scope_Key",
                schema: "links",
                table: "IdempotencyKeys",
                columns: new[] { "EnvironmentId", "Scope", "Key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_IdempotencyKeys_ExpiresUtc",
                schema: "links",
                table: "IdempotencyKeys",
                column: "ExpiresUtc");

            migrationBuilder.CreateIndex(
                name: "IX_Links_CategoryId",
                schema: "links",
                table: "Links",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_Links_DomainId_DeletedUtc",
                schema: "links",
                table: "Links",
                columns: new[] { "DomainId", "DeletedUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Links_EnvironmentId_TenantId_IsEnabled_DeletedUtc",
                schema: "links",
                table: "Links",
                columns: new[] { "EnvironmentId", "TenantId", "IsEnabled", "DeletedUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_Links_TenantId",
                schema: "links",
                table: "Links",
                column: "TenantId");

            migrationBuilder.CreateIndex(
                name: "IX_Links_ValidUntilUtc",
                schema: "links",
                table: "Links",
                column: "ValidUntilUtc");

            migrationBuilder.CreateIndex(
                name: "UX_Links_Domain_Slug",
                schema: "links",
                table: "Links",
                columns: new[] { "DomainId", "Slug" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TagMappings_TagId",
                schema: "links",
                table: "TagMappings",
                column: "TagId");

            migrationBuilder.CreateIndex(
                name: "IX_Tags_EnvironmentId_TenantId_NormalizedName",
                schema: "links",
                table: "Tags",
                columns: new[] { "EnvironmentId", "TenantId", "NormalizedName" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TenantPolicies_EnvironmentId_TenantId",
                schema: "links",
                table: "TenantPolicies",
                columns: new[] { "EnvironmentId", "TenantId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ClickEvents",
                schema: "links");

            migrationBuilder.DropTable(
                name: "Destinations",
                schema: "links");

            migrationBuilder.DropTable(
                name: "DomainVerifications",
                schema: "links");

            migrationBuilder.DropTable(
                name: "EnvironmentSettings",
                schema: "links");

            migrationBuilder.DropTable(
                name: "IdempotencyKeys",
                schema: "links");

            migrationBuilder.DropTable(
                name: "TagMappings",
                schema: "links");

            migrationBuilder.DropTable(
                name: "TenantPolicies",
                schema: "links");

            migrationBuilder.DropTable(
                name: "Links",
                schema: "links");

            migrationBuilder.DropTable(
                name: "Tags",
                schema: "links");

            migrationBuilder.DropTable(
                name: "Categories",
                schema: "links");

            migrationBuilder.DropTable(
                name: "Domains",
                schema: "links");
        }
    }
}
