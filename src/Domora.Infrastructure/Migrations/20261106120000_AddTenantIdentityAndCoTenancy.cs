using Domora.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Domora.Infrastructure.Migrations;

[DbContext(typeof(DomoraDbContext))]
[Migration("20261106120000_AddTenantIdentityAndCoTenancy")]
public partial class AddTenantIdentityAndCoTenancy : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(name: "OrganizationId", table: "Leases", type: "uuid", nullable: true);
        migrationBuilder.Sql("""
            DO $$
            DECLARE organization_id uuid;
            BEGIN
                FOR organization_id IN SELECT "Id" FROM "Organizations" LOOP
                    PERFORM set_config('app.organization_id', organization_id::text, true);
                    UPDATE "Leases" l
                    SET "OrganizationId" = p."OrganizationId"
                    FROM "Units" u
                    JOIN "Properties" p ON p."Id" = u."PropertyId"
                    WHERE u."Id" = l."UnitId" AND p."OrganizationId" = organization_id;
                END LOOP;
            END $$;
            """);
        migrationBuilder.AlterColumn<Guid>(name: "OrganizationId", table: "Leases", type: "uuid", nullable: false, oldClrType: typeof(Guid), oldType: "uuid", oldNullable: true);

        migrationBuilder.CreateTable(
            name: "Tenants",
            columns: table => new
            {
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                DisplayName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                Email = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: true),
                PhoneNumber = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                ArchivedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Tenants", x => new { x.OrganizationId, x.Id });
                table.ForeignKey("FK_Tenants_Organizations_OrganizationId", x => x.OrganizationId, "Organizations", "Id", onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.AddUniqueConstraint(name: "AK_Leases_OrganizationId_Id", table: "Leases", columns: new[] { "OrganizationId", "Id" });

        migrationBuilder.CreateTable(
            name: "LeaseTenants",
            columns: table => new
            {
                OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                LeaseId = table.Column<Guid>(type: "uuid", nullable: false),
                TenantId = table.Column<Guid>(type: "uuid", nullable: false),
                StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                EndDate = table.Column<DateOnly>(type: "date", nullable: true),
                IsPrimaryBillingContact = table.Column<bool>(type: "boolean", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_LeaseTenants", x => new { x.OrganizationId, x.LeaseId, x.TenantId });
                table.ForeignKey("FK_LeaseTenants_Leases_OrganizationId_LeaseId", x => new { x.OrganizationId, x.LeaseId }, "Leases", new[] { "OrganizationId", "Id" }, onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_LeaseTenants_Tenants_OrganizationId_TenantId", x => new { x.OrganizationId, x.TenantId }, "Tenants", new[] { "OrganizationId", "Id" }, onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex("IX_Tenants_OrganizationId_ArchivedAtUtc", "Tenants", new[] { "OrganizationId", "ArchivedAtUtc" });
        migrationBuilder.CreateIndex("IX_LeaseTenants_OrganizationId_LeaseId_EndDate", "LeaseTenants", new[] { "OrganizationId", "LeaseId", "EndDate" });
        migrationBuilder.CreateIndex("IX_LeaseTenants_OrganizationId_TenantId", "LeaseTenants", new[] { "OrganizationId", "TenantId" });

        migrationBuilder.Sql("""
            DO $$
            DECLARE organization_id uuid;
            BEGIN
                FOR organization_id IN SELECT "Id" FROM "Organizations" LOOP
                    PERFORM set_config('app.organization_id', organization_id::text, true);
                    INSERT INTO "Tenants" ("OrganizationId", "Id", "DisplayName", "CreatedAtUtc")
                    SELECT DISTINCT l."OrganizationId", l."TenantId", 'Unverified legacy tenant', now()
                    FROM "Leases" l
                    WHERE l."OrganizationId" = organization_id
                      AND l."TenantId" <> '00000000-0000-0000-0000-000000000000'
                    ON CONFLICT ("OrganizationId", "Id") DO NOTHING;

                    INSERT INTO "LeaseTenants" ("OrganizationId", "LeaseId", "TenantId", "StartDate", "EndDate", "IsPrimaryBillingContact")
                    SELECT l."OrganizationId", l."Id", l."TenantId", l."StartDate", l."EndDate", TRUE
                    FROM "Leases" l
                    WHERE l."OrganizationId" = organization_id
                      AND l."TenantId" <> '00000000-0000-0000-0000-000000000000'
                    ON CONFLICT ("OrganizationId", "LeaseId", "TenantId") DO NOTHING;
                END LOOP;
            END $$;

            CREATE OR REPLACE FUNCTION enforce_lease_organization()
            RETURNS trigger LANGUAGE plpgsql AS $$
            DECLARE actual_organization_id uuid;
            BEGIN
                SELECT p."OrganizationId" INTO actual_organization_id
                FROM "Units" u JOIN "Properties" p ON p."Id" = u."PropertyId"
                WHERE u."Id" = NEW."UnitId";
                IF actual_organization_id IS NULL THEN
                    -- Leave inaccessible or missing units to the established RLS and FK checks.
                    RETURN NEW;
                END IF;
                IF NEW."OrganizationId" = '00000000-0000-0000-0000-000000000000' THEN
                    NEW."OrganizationId" := actual_organization_id;
                ELSIF NEW."OrganizationId" <> actual_organization_id THEN
                    RAISE EXCEPTION 'Lease organization must match unit organization' USING ERRCODE = '23514';
                END IF;
                RETURN NEW;
            END $$;
            CREATE TRIGGER "TR_Leases_Organization"
            BEFORE INSERT OR UPDATE OF "UnitId", "OrganizationId" ON "Leases"
            FOR EACH ROW EXECUTE FUNCTION enforce_lease_organization();

            CREATE OR REPLACE FUNCTION create_legacy_lease_tenant()
            RETURNS trigger LANGUAGE plpgsql AS $$
            BEGIN
                IF NEW."TenantId" <> '00000000-0000-0000-0000-000000000000' THEN
                    INSERT INTO "Tenants" ("OrganizationId", "Id", "DisplayName", "CreatedAtUtc")
                    VALUES (NEW."OrganizationId", NEW."TenantId", 'Unverified legacy tenant', now())
                    ON CONFLICT ("OrganizationId", "Id") DO NOTHING;
                    INSERT INTO "LeaseTenants" ("OrganizationId", "LeaseId", "TenantId", "StartDate", "EndDate", "IsPrimaryBillingContact")
                    VALUES (NEW."OrganizationId", NEW."Id", NEW."TenantId", NEW."StartDate", NEW."EndDate", TRUE)
                    ON CONFLICT ("OrganizationId", "LeaseId", "TenantId") DO NOTHING;
                END IF;
                RETURN NEW;
            END $$;
            CREATE TRIGGER "TR_Leases_LegacyTenant"
            AFTER INSERT ON "Leases" FOR EACH ROW EXECUTE FUNCTION create_legacy_lease_tenant();

            CREATE OR REPLACE FUNCTION validate_active_lease_tenants()
            RETURNS trigger LANGUAGE plpgsql AS $$
            DECLARE target_organization_id uuid; target_lease_id uuid; tenant_count integer; primary_count integer; lease_status text;
            BEGIN
                IF TG_TABLE_NAME = 'Leases' THEN
                    target_organization_id := COALESCE(NEW."OrganizationId", OLD."OrganizationId");
                    target_lease_id := COALESCE(NEW."Id", OLD."Id");
                ELSE
                    target_organization_id := COALESCE(NEW."OrganizationId", OLD."OrganizationId");
                    target_lease_id := COALESCE(NEW."LeaseId", OLD."LeaseId");
                END IF;
                SELECT "Status" INTO lease_status FROM "Leases" WHERE "OrganizationId" = target_organization_id AND "Id" = target_lease_id;
                IF lease_status = 'Active' THEN
                    SELECT count(*), count(*) FILTER (WHERE "IsPrimaryBillingContact") INTO tenant_count, primary_count
                    FROM "LeaseTenants" WHERE "OrganizationId" = target_organization_id AND "LeaseId" = target_lease_id AND "EndDate" IS NULL;
                    IF tenant_count = 0 OR primary_count <> 1 THEN
                        RAISE EXCEPTION 'An active lease must have active tenants and exactly one primary billing contact' USING ERRCODE = '23514';
                    END IF;
                END IF;
                RETURN NULL;
            END $$;
            CREATE CONSTRAINT TRIGGER "TR_LeaseTenants_ActivePrimary"
            AFTER INSERT OR UPDATE OR DELETE ON "LeaseTenants" DEFERRABLE INITIALLY DEFERRED
            FOR EACH ROW EXECUTE FUNCTION validate_active_lease_tenants();
            CREATE CONSTRAINT TRIGGER "TR_Leases_ActivePrimary"
            AFTER INSERT OR UPDATE ON "Leases" DEFERRABLE INITIALLY DEFERRED
            FOR EACH ROW EXECUTE FUNCTION validate_active_lease_tenants();
            """);

        migrationBuilder.Sql("""
            ALTER TABLE "Tenants" ENABLE ROW LEVEL SECURITY;
            ALTER TABLE "Tenants" FORCE ROW LEVEL SECURITY;
            CREATE POLICY "Tenants_OrganizationIsolation" ON "Tenants"
            USING ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
            WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);

            ALTER TABLE "LeaseTenants" ENABLE ROW LEVEL SECURITY;
            ALTER TABLE "LeaseTenants" FORCE ROW LEVEL SECURITY;
            CREATE POLICY "LeaseTenants_OrganizationIsolation" ON "LeaseTenants"
            USING ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid)
            WITH CHECK ("OrganizationId" = NULLIF(current_setting('app.organization_id', true), '')::uuid);
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DROP TRIGGER IF EXISTS "TR_LeaseTenants_ActivePrimary" ON "LeaseTenants";
            DROP TRIGGER IF EXISTS "TR_Leases_ActivePrimary" ON "Leases";
            DROP FUNCTION IF EXISTS validate_active_lease_tenants();
            DROP TRIGGER IF EXISTS "TR_Leases_LegacyTenant" ON "Leases";
            DROP FUNCTION IF EXISTS create_legacy_lease_tenant();
            DROP TRIGGER IF EXISTS "TR_Leases_Organization" ON "Leases";
            DROP FUNCTION IF EXISTS enforce_lease_organization();
            DROP POLICY IF EXISTS "LeaseTenants_OrganizationIsolation" ON "LeaseTenants";
            DROP POLICY IF EXISTS "Tenants_OrganizationIsolation" ON "Tenants";
            ALTER TABLE "LeaseTenants" NO FORCE ROW LEVEL SECURITY;
            ALTER TABLE "LeaseTenants" DISABLE ROW LEVEL SECURITY;
            ALTER TABLE "Tenants" NO FORCE ROW LEVEL SECURITY;
            ALTER TABLE "Tenants" DISABLE ROW LEVEL SECURITY;
            """);
        migrationBuilder.DropTable("LeaseTenants");
        migrationBuilder.DropTable("Tenants");
        migrationBuilder.DropUniqueConstraint(name: "AK_Leases_OrganizationId_Id", table: "Leases");
        migrationBuilder.DropColumn(name: "OrganizationId", table: "Leases");
    }
}
