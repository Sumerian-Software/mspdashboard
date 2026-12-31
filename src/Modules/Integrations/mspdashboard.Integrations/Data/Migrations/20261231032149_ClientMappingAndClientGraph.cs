using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace mspdashboard.Integrations.Data.Migrations
{
    /// <inheritdoc />
    public partial class ClientMappingAndClientGraph : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ClientGraphConnections",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    EstateClientId = table.Column<Guid>(type: "uuid", nullable: false),
                    DirectoryTenantId = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    ClientId = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ClientSecretProtected = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    IntuneAvailable = table.Column<bool>(type: "boolean", nullable: true),
                    IntuneMessage = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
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
                    table.PrimaryKey("PK_ClientGraphConnections", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "EstateClients",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    DisplayName = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EstateClients", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "EstateClientSources",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ClientId = table.Column<Guid>(type: "uuid", nullable: false),
                    Provider = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    ResourceType = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    ExternalId = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    DisplayName = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EstateClientSources", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ClientGraphConnections_EstateClientId",
                table: "ClientGraphConnections",
                column: "EstateClientId");

            migrationBuilder.CreateIndex(
                name: "IX_ClientGraphConnections_TenantId_DirectoryTenantId",
                table: "ClientGraphConnections",
                columns: new[] { "TenantId", "DirectoryTenantId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EstateClients_TenantId_DisplayName",
                table: "EstateClients",
                columns: new[] { "TenantId", "DisplayName" });

            migrationBuilder.CreateIndex(
                name: "IX_EstateClientSources_ClientId",
                table: "EstateClientSources",
                column: "ClientId");

            migrationBuilder.CreateIndex(
                name: "IX_EstateClientSources_TenantId_Provider_ResourceType_External~",
                table: "EstateClientSources",
                columns: new[] { "TenantId", "Provider", "ResourceType", "ExternalId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ClientGraphConnections");

            migrationBuilder.DropTable(
                name: "EstateClients");

            migrationBuilder.DropTable(
                name: "EstateClientSources");
        }
    }
}
