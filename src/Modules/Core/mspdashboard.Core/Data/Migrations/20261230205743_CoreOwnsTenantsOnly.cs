using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace mspdashboard.Core.Data.Migrations
{
    /// <inheritdoc />
    public partial class CoreOwnsTenantsOnly : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Identity tables stay in the database. Identity now maps them with IdentityDbContext.
            // Earlier Core migrations still create those tables for new databases.
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }
}
