using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace mspdashboard.Identity.Data.Migrations
{
    /// <inheritdoc />
    public partial class IdentityRbac : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // ASP.NET Identity, SSO, and API key tables already exist from Core migrations.
            // This first Identity migration only adds RBAC tables.
            migrationBuilder.CreateTable(
                name: "RbacAuditEvents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ActorUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    ActorEmail = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    Action = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    TargetType = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    TargetId = table.Column<Guid>(type: "uuid", nullable: true),
                    Detail = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RbacAuditEvents", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "RbacRoles",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Description = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: true),
                    IsSystem = table.Column<bool>(type: "boolean", nullable: false),
                    SystemKey = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RbacRoles", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "RbacRolePermissions",
                columns: table => new
                {
                    RoleId = table.Column<Guid>(type: "uuid", nullable: false),
                    Permission = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RbacRolePermissions", x => new { x.RoleId, x.Permission });
                    table.ForeignKey(
                        name: "FK_RbacRolePermissions_RbacRoles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "RbacRoles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "RbacUserRoleAssignments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    RoleId = table.Column<Guid>(type: "uuid", nullable: false),
                    ClientId = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    TenantId = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RbacUserRoleAssignments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RbacUserRoleAssignments_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_RbacUserRoleAssignments_RbacRoles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "RbacRoles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_RbacAuditEvents_TenantId_CreatedAt",
                table: "RbacAuditEvents",
                columns: new[] { "TenantId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_RbacRoles_TenantId_Name",
                table: "RbacRoles",
                columns: new[] { "TenantId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RbacRoles_TenantId_SystemKey",
                table: "RbacRoles",
                columns: new[] { "TenantId", "SystemKey" },
                unique: true,
                filter: "\"SystemKey\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_RbacUserRoleAssignments_RoleId",
                table: "RbacUserRoleAssignments",
                column: "RoleId");

            migrationBuilder.CreateIndex(
                name: "IX_RbacUserRoleAssignments_TenantId_UserId",
                table: "RbacUserRoleAssignments",
                columns: new[] { "TenantId", "UserId" });

            migrationBuilder.CreateIndex(
                name: "IX_RbacUserRoleAssignments_UserId_RoleId",
                table: "RbacUserRoleAssignments",
                columns: new[] { "UserId", "RoleId" },
                unique: true,
                filter: "\"ClientId\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_RbacUserRoleAssignments_UserId_RoleId_ClientId",
                table: "RbacUserRoleAssignments",
                columns: new[] { "UserId", "RoleId", "ClientId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RbacAuditEvents");

            migrationBuilder.DropTable(
                name: "RbacRolePermissions");

            migrationBuilder.DropTable(
                name: "RbacUserRoleAssignments");

            migrationBuilder.DropTable(
                name: "RbacRoles");
        }
    }
}
