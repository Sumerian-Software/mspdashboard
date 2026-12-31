using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace mspdashboard.Integrations.Data.Migrations
{
    /// <inheritdoc />
    public partial class ProtectHuntressApiKey : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ApiKeyProtected",
                table: "HuntressConnections",
                type: "character varying(4000)",
                maxLength: 4000,
                nullable: true);

            // Existing plaintext ApiKey values are rewritten after migrate by HuntressApiKeyRewriter.
            // Data Protection needs the host key ring, so this migration only adds the column.
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ApiKeyProtected",
                table: "HuntressConnections");
        }
    }
}
