using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace mspdashboard.Integrations.Data.Migrations
{
    /// <inheritdoc />
    public partial class FirstWaveConnections : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AutotaskConnections",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Username = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    SecretProtected = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    ApiIntegrationCodeProtected = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    ZoneUrl = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    LastCheckSucceeded = table.Column<bool>(type: "boolean", nullable: true),
                    LastCheckFailureCode = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    LastCheckMessage = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    LastCheckLiveFact = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    LastCheckedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    LastSyncSucceeded = table.Column<bool>(type: "boolean", nullable: true),
                    LastSyncFailureCode = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    LastSyncMessage = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    LastSyncCountsJson = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    LastSyncedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AutotaskConnections", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ConnectWiseConnections",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    InstanceUrl = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    CompanyId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    PublicKey = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    PrivateKeyProtected = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    ClientIdProtected = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    LastCheckSucceeded = table.Column<bool>(type: "boolean", nullable: true),
                    LastCheckFailureCode = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    LastCheckMessage = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    LastCheckLiveFact = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    LastCheckedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    LastSyncSucceeded = table.Column<bool>(type: "boolean", nullable: true),
                    LastSyncFailureCode = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    LastSyncMessage = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    LastSyncCountsJson = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    LastSyncedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ConnectWiseConnections", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "HuntressConnections",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ApiBaseUrl = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    ApiKey = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ApiSecretProtected = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    LastCheckSucceeded = table.Column<bool>(type: "boolean", nullable: true),
                    LastCheckFailureCode = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    LastCheckMessage = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    LastCheckLiveFact = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    LastCheckedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    LastSyncSucceeded = table.Column<bool>(type: "boolean", nullable: true),
                    LastSyncFailureCode = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    LastSyncMessage = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    LastSyncCountsJson = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    LastSyncedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HuntressConnections", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ItGlueConnections",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ApiBaseUrl = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    ApiKeyProtected = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    LastCheckSucceeded = table.Column<bool>(type: "boolean", nullable: true),
                    LastCheckFailureCode = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    LastCheckMessage = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    LastCheckLiveFact = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    LastCheckedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    LastSyncSucceeded = table.Column<bool>(type: "boolean", nullable: true),
                    LastSyncFailureCode = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    LastSyncMessage = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    LastSyncCountsJson = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    LastSyncedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ItGlueConnections", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MicrosoftGraphConnections",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    DirectoryTenantId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    ClientId = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ClientSecretProtected = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    LastCheckSucceeded = table.Column<bool>(type: "boolean", nullable: true),
                    LastCheckFailureCode = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    LastCheckMessage = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    LastCheckLiveFact = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    LastCheckedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    LastSyncSucceeded = table.Column<bool>(type: "boolean", nullable: true),
                    LastSyncFailureCode = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    LastSyncMessage = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    LastSyncCountsJson = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    LastSyncedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MicrosoftGraphConnections", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "NinjaOneConnections",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    InstanceUrl = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    ClientId = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ClientSecretProtected = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    LastCheckSucceeded = table.Column<bool>(type: "boolean", nullable: true),
                    LastCheckFailureCode = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    LastCheckMessage = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    LastCheckLiveFact = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    LastCheckedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    LastSyncSucceeded = table.Column<bool>(type: "boolean", nullable: true),
                    LastSyncFailureCode = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    LastSyncMessage = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    LastSyncCountsJson = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    LastSyncedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_NinjaOneConnections", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "QuickBooksConnections",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ClientId = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ClientSecretProtected = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    Environment = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    RedirectUri = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    RealmId = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    RefreshTokenProtected = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    AccessTokenProtected = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    AccessTokenExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    OauthNonce = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                    LastCheckSucceeded = table.Column<bool>(type: "boolean", nullable: true),
                    LastCheckFailureCode = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    LastCheckMessage = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    LastCheckLiveFact = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    LastCheckedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    LastSyncSucceeded = table.Column<bool>(type: "boolean", nullable: true),
                    LastSyncFailureCode = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    LastSyncMessage = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    LastSyncCountsJson = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    LastSyncedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QuickBooksConnections", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "SyncedRecords",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Provider = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    ResourceType = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    ExternalId = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    DisplayName = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    PayloadJson = table.Column<string>(type: "text", nullable: false),
                    SyncedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SyncedRecords", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AutotaskConnections_TenantId",
                table: "AutotaskConnections",
                column: "TenantId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ConnectWiseConnections_TenantId",
                table: "ConnectWiseConnections",
                column: "TenantId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_HuntressConnections_TenantId",
                table: "HuntressConnections",
                column: "TenantId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ItGlueConnections_TenantId",
                table: "ItGlueConnections",
                column: "TenantId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_MicrosoftGraphConnections_TenantId",
                table: "MicrosoftGraphConnections",
                column: "TenantId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_NinjaOneConnections_TenantId",
                table: "NinjaOneConnections",
                column: "TenantId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_QuickBooksConnections_TenantId",
                table: "QuickBooksConnections",
                column: "TenantId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SyncedRecords_TenantId_Provider_ResourceType_ExternalId",
                table: "SyncedRecords",
                columns: new[] { "TenantId", "Provider", "ResourceType", "ExternalId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AutotaskConnections");

            migrationBuilder.DropTable(
                name: "ConnectWiseConnections");

            migrationBuilder.DropTable(
                name: "HuntressConnections");

            migrationBuilder.DropTable(
                name: "ItGlueConnections");

            migrationBuilder.DropTable(
                name: "MicrosoftGraphConnections");

            migrationBuilder.DropTable(
                name: "NinjaOneConnections");

            migrationBuilder.DropTable(
                name: "QuickBooksConnections");

            migrationBuilder.DropTable(
                name: "SyncedRecords");
        }
    }
}
