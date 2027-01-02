using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Domora.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddManagerFinancialVisibility : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_OrganizationMemberships_Role",
                table: "OrganizationMemberships");

            migrationBuilder.AddUniqueConstraint(
                name: "AK_OrganizationMemberships_OrganizationId_Id",
                table: "OrganizationMemberships",
                columns: new[] { "OrganizationId", "Id" });

            migrationBuilder.CreateTable(
                name: "ManagerFinancialVisibilityGrantEvents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                    MembershipId = table.Column<Guid>(type: "uuid", nullable: false),
                    ManagerUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    ActorUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Action = table.Column<string>(type: "text", nullable: false),
                    OccurredAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ManagerFinancialVisibilityGrantEvents", x => x.Id);
                    table.CheckConstraint("CK_ManagerFinancialVisibilityGrantEvents_Action", "\"Action\" IN ('Granted', 'Revoked')");
                    table.ForeignKey(
                        name: "FK_ManagerFinancialVisibilityGrantEvents_Organizations_Organiz~",
                        column: x => x.OrganizationId,
                        principalTable: "Organizations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ManagerFinancialVisibilityGrantEvents_Users_ActorUserId",
                        column: x => x.ActorUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ManagerFinancialVisibilityGrantEvents_Users_ManagerUserId",
                        column: x => x.ManagerUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ManagerFinancialVisibilityGrants",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                    MembershipId = table.Column<Guid>(type: "uuid", nullable: false),
                    GrantedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    GrantedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ManagerFinancialVisibilityGrants", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ManagerFinancialVisibilityGrants_OrganizationMemberships_Or~",
                        columns: x => new { x.OrganizationId, x.MembershipId },
                        principalTable: "OrganizationMemberships",
                        principalColumns: new[] { "OrganizationId", "Id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ManagerFinancialVisibilityGrants_Users_GrantedByUserId",
                        column: x => x.GrantedByUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_OrganizationMemberships_Role",
                table: "OrganizationMemberships",
                sql: "\"Role\" IN ('Owner', 'Manager', 'Member', 'Finance')");

            migrationBuilder.CreateIndex(
                name: "IX_ManagerFinancialVisibilityGrantEvents_ActorUserId",
                table: "ManagerFinancialVisibilityGrantEvents",
                column: "ActorUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ManagerFinancialVisibilityGrantEvents_ManagerUserId",
                table: "ManagerFinancialVisibilityGrantEvents",
                column: "ManagerUserId");

            migrationBuilder.CreateIndex(
                name: "IX_ManagerFinancialVisibilityGrantEvents_OrganizationId_Member~",
                table: "ManagerFinancialVisibilityGrantEvents",
                columns: new[] { "OrganizationId", "MembershipId", "OccurredAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_ManagerFinancialVisibilityGrants_GrantedByUserId",
                table: "ManagerFinancialVisibilityGrants",
                column: "GrantedByUserId");

            migrationBuilder.CreateIndex(
                name: "UX_ManagerFinancialVisibilityGrants_OrganizationId_MembershipId",
                table: "ManagerFinancialVisibilityGrants",
                columns: new[] { "OrganizationId", "MembershipId" },
                unique: true);

            migrationBuilder.Sql("""
                ALTER TABLE "ManagerFinancialVisibilityGrants" ENABLE ROW LEVEL SECURITY;
                ALTER TABLE "ManagerFinancialVisibilityGrants" FORCE ROW LEVEL SECURITY;
                CREATE POLICY "ManagerFinancialVisibilityGrants_OrganizationIsolation"
                ON "ManagerFinancialVisibilityGrants"
                USING ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
                WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

                ALTER TABLE "ManagerFinancialVisibilityGrantEvents" ENABLE ROW LEVEL SECURITY;
                ALTER TABLE "ManagerFinancialVisibilityGrantEvents" FORCE ROW LEVEL SECURITY;
                CREATE POLICY "ManagerFinancialVisibilityGrantEvents_OrganizationIsolation"
                ON "ManagerFinancialVisibilityGrantEvents"
                USING ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
                WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP POLICY IF EXISTS "ManagerFinancialVisibilityGrantEvents_OrganizationIsolation" ON "ManagerFinancialVisibilityGrantEvents";
                ALTER TABLE "ManagerFinancialVisibilityGrantEvents" NO FORCE ROW LEVEL SECURITY;
                ALTER TABLE "ManagerFinancialVisibilityGrantEvents" DISABLE ROW LEVEL SECURITY;
                DROP POLICY IF EXISTS "ManagerFinancialVisibilityGrants_OrganizationIsolation" ON "ManagerFinancialVisibilityGrants";
                ALTER TABLE "ManagerFinancialVisibilityGrants" NO FORCE ROW LEVEL SECURITY;
                ALTER TABLE "ManagerFinancialVisibilityGrants" DISABLE ROW LEVEL SECURITY;
                """);
            migrationBuilder.DropTable(
                name: "ManagerFinancialVisibilityGrantEvents");

            migrationBuilder.DropTable(
                name: "ManagerFinancialVisibilityGrants");

            migrationBuilder.DropUniqueConstraint(
                name: "AK_OrganizationMemberships_OrganizationId_Id",
                table: "OrganizationMemberships");

            migrationBuilder.DropCheckConstraint(
                name: "CK_OrganizationMemberships_Role",
                table: "OrganizationMemberships");

            migrationBuilder.AddCheckConstraint(
                name: "CK_OrganizationMemberships_Role",
                table: "OrganizationMemberships",
                sql: "\"Role\" IN ('Owner', 'Member', 'Finance')");
        }
    }
}
