using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace mspdashboard.Integrations.Data.Migrations
{
    /// <inheritdoc />
    public partial class HaloPsaSnapshotSync : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "LastSyncCountsJson",
                table: "HaloPsaConnections",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LastSyncFailureCode",
                table: "HaloPsaConnections",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LastSyncMessage",
                table: "HaloPsaConnections",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "LastSyncSucceeded",
                table: "HaloPsaConnections",
                type: "boolean",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "LastSyncedAt",
                table: "HaloPsaConnections",
                type: "timestamp with time zone",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LastSyncCountsJson",
                table: "HaloPsaConnections");

            migrationBuilder.DropColumn(
                name: "LastSyncFailureCode",
                table: "HaloPsaConnections");

            migrationBuilder.DropColumn(
                name: "LastSyncMessage",
                table: "HaloPsaConnections");

            migrationBuilder.DropColumn(
                name: "LastSyncSucceeded",
                table: "HaloPsaConnections");

            migrationBuilder.DropColumn(
                name: "LastSyncedAt",
                table: "HaloPsaConnections");
        }
    }
}
