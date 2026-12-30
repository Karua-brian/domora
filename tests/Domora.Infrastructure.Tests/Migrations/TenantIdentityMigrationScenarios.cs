using Domora.Application.Common.Context;
using Domora.Domain.Tenants;
using Domora.Domain.Leasing;
using Domora.Infrastructure.Persistence;
using Domora.Infrastructure.Persistence.Interceptors;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Domora.Infrastructure.Tests.Migrations;

public sealed class TenantIdentityMigrationScenarios
{
    private const string BeforeTenantMigration = "20261103130000_AddInvoiceVoids";
    private const string TenantMigration = "20261106120000_AddTenantIdentityAndCoTenancy";

    [TenantMigrationFact]
    public async Task Run_explicit_wrapper_migration_scenario()
    {
        var mode = Environment.GetEnvironmentVariable("DOMORA_TENANT_MIGRATION_SCENARIO");
        mode = TenantIdentityMigrationTestConfiguration.RequireMode(mode);
        var databaseName = TenantIdentityMigrationTestConfiguration.RequireDatabaseName(
            Environment.GetEnvironmentVariable("DOMORA_TENANT_MIGRATION_DATABASE"));
        var connection = TenantIdentityMigrationTestConfiguration.BuildApplicationConnection(
            Environment.GetEnvironmentVariable("DomoraTest"), databaseName);
        var options = new DbContextOptionsBuilder<DomoraDbContext>().UseNpgsql(connection).Options;

        await using var setup = new DomoraDbContext(options);
        var identity = await setup.Database.SqlQueryRaw<string>(
            "SELECT current_database() || '|' || current_user AS \"Value\"").SingleAsync();
        Assert.Equal($"{databaseName}|domora_app", identity);
        var migrator = setup.GetInfrastructure().GetRequiredService<IMigrator>();
        await migrator.MigrateAsync(BeforeTenantMigration);
        var seeded = await SeedLegacyAsync(options);
        if (mode == "up")
            await VerifyUpAsync(options, migrator, seeded);
        else
            await VerifyDownAsync(options, migrator, seeded);
    }

    private static async Task<LegacyIds> SeedLegacyAsync(DbContextOptions<DomoraDbContext> options)
    {
        var sharedLegacyId = Guid.NewGuid();
        var first = await SeedOrganizationAsync(options, sharedLegacyId, 2, "Legacy A");
        var second = await SeedOrganizationAsync(options, sharedLegacyId, 1, "Legacy B");
        return new LegacyIds(sharedLegacyId, first.OrganizationId, second.OrganizationId,
            first.LeaseIds.Concat(second.LeaseIds).ToArray(), first.InvoiceIds.Concat(second.InvoiceIds).ToArray(),
            first.PaymentIds.Concat(second.PaymentIds).ToArray(), first.AllocationIds.Concat(second.AllocationIds).ToArray());
    }

    private static async Task<OrgSeed> SeedOrganizationAsync(DbContextOptions<DomoraDbContext> options, Guid legacyTenantId, int leaseCount, string label)
    {
        var organizationId = Guid.NewGuid();
        var leaseIds = new List<Guid>();
        var invoiceIds = new List<Guid>();
        for (var i = 0; i < leaseCount; i++)
        {
            leaseIds.Add(Guid.NewGuid());
            invoiceIds.Add(Guid.NewGuid());
        }
        var paymentId = Guid.NewGuid();
        var allocationId = Guid.NewGuid();
        var paymentReference = $"MIGRATION-{Guid.NewGuid():N}";
        await using (var context = CreateContext(options, organizationId))
        await using (var tx = await context.Database.BeginTransactionAsync())
        {
            var connection = (NpgsqlConnection)context.Database.GetDbConnection();
            var transaction = (NpgsqlTransaction)tx.GetDbTransaction();
            await ExecuteHistoricalInsertAsync(connection, transaction,
                "INSERT INTO \"Organizations\" (\"Id\", \"Name\") VALUES (@id, @name)",
                new("id", organizationId), new("name", $"{label} {organizationId:N}"));

            var activeOrganization = await new NpgsqlCommand(
                "SELECT current_setting('app.organization_id', true)", connection, transaction).ExecuteScalarAsync();
            Assert.Equal(organizationId.ToString(), activeOrganization as string);

            for (var i = 0; i < leaseCount; i++)
            {
                var propertyId = Guid.NewGuid();
                var unitId = Guid.NewGuid();
                await ExecuteHistoricalInsertAsync(connection, transaction,
                    "INSERT INTO \"Properties\" (\"Id\", \"OrganizationId\", \"Name\") VALUES (@id, @organizationId, @name)",
                    new("id", propertyId), new("organizationId", organizationId), new("name", $"{label} property {i} {propertyId:N}"));
                await ExecuteHistoricalInsertAsync(connection, transaction,
                    "INSERT INTO \"Units\" (\"Id\", \"PropertyId\", \"Number\", \"Type\", \"Status\", \"Version\") VALUES (@id, @propertyId, @number, 'Apartment', 'Occupied', @version)",
                    new("id", unitId), new("propertyId", propertyId), new("number", $"{label}-{i}-{unitId:N}"), new("version", Guid.NewGuid()));
                await ExecuteHistoricalInsertAsync(connection, transaction,
                    "INSERT INTO \"Leases\" (\"Id\", \"UnitId\", \"TenantId\", \"StartDate\", \"MonthlyRent\", \"Currency\", \"Status\", \"Version\") VALUES (@id, @unitId, @tenantId, @startDate, 1000, 'KES', 'Active', @version)",
                    new("id", leaseIds[i]), new("unitId", unitId), new("tenantId", legacyTenantId), new("startDate", new DateOnly(2026, 1, 1)), new("version", Guid.NewGuid()));
                await ExecuteHistoricalInsertAsync(connection, transaction,
                    "INSERT INTO \"Invoices\" (\"Id\", \"OrganizationId\", \"LeaseId\", \"Amount\", \"Currency\", \"DueDate\", \"Status\", \"Type\", \"Version\") VALUES (@id, @organizationId, @leaseId, 1000, 'KES', @dueDate, 'Pending', 'Rent', @version)",
                    new("id", invoiceIds[i]), new("organizationId", organizationId), new("leaseId", leaseIds[i]), new("dueDate", new DateOnly(2026, 12, 1)), new("version", Guid.NewGuid()));
            }

            await ExecuteHistoricalInsertAsync(connection, transaction,
                "INSERT INTO \"Payments\" (\"Id\", \"OrganizationId\", \"TotalAmount\", \"TotalCurrency\", \"UnallocatedAmount\", \"UnallocatedCurrency\", \"PaidAt\", \"Reference\", \"Status\", \"Version\") VALUES (@id, @organizationId, 500, 'KES', 0, 'KES', @paidAt, @reference, 'Active', @version)",
                new("id", paymentId), new("organizationId", organizationId), new("paidAt", DateTimeOffset.UtcNow), new("reference", paymentReference), new("version", Guid.NewGuid()));
            await ExecuteHistoricalInsertAsync(connection, transaction,
                "INSERT INTO \"PaymentAllocations\" (\"Id\", \"OrganizationId\", \"PaymentId\", \"InvoiceId\", \"Amount\", \"Currency\") VALUES (@id, @organizationId, @paymentId, @invoiceId, 500, 'KES')",
                new("id", allocationId), new("organizationId", organizationId), new("paymentId", paymentId), new("invoiceId", invoiceIds[0]));
            await tx.CommitAsync();
        }
        return new OrgSeed(organizationId, leaseIds.ToArray(), invoiceIds.ToArray(), [paymentId], [allocationId]);
    }

    private static async Task ExecuteHistoricalInsertAsync(
        NpgsqlConnection connection,
        NpgsqlTransaction transaction,
        string sql,
        params NpgsqlParameter[] parameters)
    {
        await using var command = new NpgsqlCommand(sql, connection, transaction);
        command.Parameters.AddRange(parameters);
        await command.ExecuteNonQueryAsync();
    }

    private static async Task VerifyUpAsync(DbContextOptions<DomoraDbContext> options, IMigrator migrator, LegacyIds ids)
    {
        await migrator.MigrateAsync(TenantMigration);
        await using var context = CreateContext(options, ids.OrganizationA);
        await using var tx = await context.Database.BeginTransactionAsync();
        Assert.Equal(2, await context.Leases.CountAsync());
        Assert.Equal(2, await context.Leases.CountAsync(x => x.TenantId == ids.LegacyTenantId));
        Assert.All(ids.LeaseIds.Take(2), id => Assert.Contains(id, context.Leases.Select(x => x.Id)));
        Assert.Single(await context.Tenants.Where(x => x.Id == ids.LegacyTenantId).ToListAsync());
        Assert.Equal(2, await context.LeaseTenants.CountAsync(x => x.TenantId == ids.LegacyTenantId));
        Assert.Equal(2, await context.LeaseTenants.CountAsync(x => x.IsPrimaryBillingContact));
        Assert.Equal(2, await context.Invoices.CountAsync());
        Assert.Single(await context.Payments.ToListAsync());
        Assert.Single(await context.PaymentAllocations.ToListAsync());
        Assert.All(ids.InvoiceIds.Take(2), id => Assert.Contains(id, context.Invoices.Select(x => x.Id)));
        Assert.Contains(ids.PaymentIds[0], context.Payments.Select(x => x.Id));
        Assert.Contains(ids.AllocationIds[0], context.PaymentAllocations.Select(x => x.Id));
        var fkCount = await context.Database.SqlQueryRaw<int>("SELECT count(*)::int AS \"Value\" FROM pg_constraint WHERE conname IN ('FK_LeaseTenants_Leases_OrganizationId_LeaseId','FK_LeaseTenants_Tenants_OrganizationId_TenantId')").SingleAsync();
        Assert.Equal(2, fkCount);
        var rlsCount = await context.Database.SqlQueryRaw<int>("SELECT count(*)::int AS \"Value\" FROM pg_class c JOIN pg_namespace n ON n.oid=c.relnamespace WHERE n.nspname='public' AND c.relname IN ('Tenants','LeaseTenants') AND c.relrowsecurity AND c.relforcerowsecurity").SingleAsync();
        Assert.Equal(2, rlsCount);
        var primaryValidity = await context.Database.SqlQueryRaw<int>("SELECT count(*)::int AS \"Value\" FROM \"LeaseTenants\" lt JOIN \"Leases\" l ON l.\"OrganizationId\"=lt.\"OrganizationId\" AND l.\"Id\"=lt.\"LeaseId\" JOIN \"Tenants\" t ON t.\"OrganizationId\"=lt.\"OrganizationId\" AND t.\"Id\"=lt.\"TenantId\" WHERE lt.\"IsPrimaryBillingContact\" AND lt.\"EndDate\" IS NULL").SingleAsync();
        Assert.Equal(2, primaryValidity);
        Assert.Equal(2, await context.LeaseTenants.Join(context.Leases, a => new { a.OrganizationId, a.LeaseId }, l => new { l.OrganizationId, LeaseId = l.Id }, (a, l) => a).CountAsync());
        await tx.CommitAsync();
        await using var orgB = CreateContext(options, ids.OrganizationB);
        await using var txB = await orgB.Database.BeginTransactionAsync();
        Assert.Single(await orgB.Tenants.Where(x => x.Id == ids.LegacyTenantId).ToListAsync());
        Assert.Single(await orgB.LeaseTenants.Where(x => x.TenantId == ids.LegacyTenantId).ToListAsync());
        await txB.CommitAsync();
    }

    private static async Task VerifyDownAsync(DbContextOptions<DomoraDbContext> options, IMigrator migrator, LegacyIds ids)
    {
        await migrator.MigrateAsync(TenantMigration);
        Guid addedTenantId;
        Guid addedAssociationLeaseId;
        await using (var context = CreateContext(options, ids.OrganizationA))
        await using (var tx = await context.Database.BeginTransactionAsync())
        {
            var tenant = Tenant.Create(ids.OrganizationA, "Post-migration tenant");
            addedTenantId = tenant.Id;
            await context.Tenants.AddAsync(tenant);
            var leaseId = await context.Leases.Select(x => x.Id).FirstAsync();
            addedAssociationLeaseId = leaseId;
            await context.LeaseTenants.AddAsync(LeaseTenant.Create(leaseId, tenant.Id, ids.OrganizationA, new DateOnly(2026, 12, 1)));
            await context.SaveChangesAsync(); await tx.CommitAsync();
        }
        await using (var beforeDown = CreateContext(options, ids.OrganizationA))
        await using (var tx = await beforeDown.Database.BeginTransactionAsync())
        {
            Assert.NotNull(await beforeDown.Tenants.SingleOrDefaultAsync(x => x.Id == addedTenantId));
            Assert.NotNull(await beforeDown.LeaseTenants.SingleOrDefaultAsync(x => x.LeaseId == addedAssociationLeaseId && x.TenantId == addedTenantId));
            await tx.CommitAsync();
        }
        await migrator.MigrateAsync(BeforeTenantMigration);
        await using var verify = new DomoraDbContext(options);
        Assert.Equal(0, await verify.Database.SqlQueryRaw<int>("SELECT count(*)::int AS \"Value\" FROM information_schema.tables WHERE table_schema='public' AND table_name IN ('Tenants','LeaseTenants')").SingleAsync());
        Assert.Equal(0, await verify.Database.SqlQueryRaw<int>("SELECT count(*)::int AS \"Value\" FROM information_schema.columns WHERE table_schema='public' AND table_name='Leases' AND column_name='OrganizationId'").SingleAsync());
        foreach (var (organizationId, slice) in new[] { (ids.OrganizationA, 0), (ids.OrganizationB, 2) })
        {
            await using var context = CreateContext(options, organizationId);
            await using var tx = await context.Database.BeginTransactionAsync();
            var leaseIds = slice == 0 ? ids.LeaseIds.Take(2) : ids.LeaseIds.Skip(2);
            var invoiceIds = slice == 0 ? ids.InvoiceIds.Take(2) : ids.InvoiceIds.Skip(2);
            var paymentId = slice == 0 ? ids.PaymentIds[0] : ids.PaymentIds[1];
            var allocationId = slice == 0 ? ids.AllocationIds[0] : ids.AllocationIds[1];
            foreach (var id in leaseIds)
                Assert.Equal(1, await context.Database.SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM \"Leases\" WHERE \"Id\" = {id} AND \"TenantId\" = {ids.LegacyTenantId}").SingleAsync());
            foreach (var id in invoiceIds)
                Assert.Equal(1, await context.Database.SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM \"Invoices\" WHERE \"Id\" = {id}").SingleAsync());
            Assert.Equal(1, await context.Database.SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM \"Payments\" WHERE \"Id\" = {paymentId}").SingleAsync());
            Assert.Equal(1, await context.Database.SqlQuery<int>($"SELECT count(*)::int AS \"Value\" FROM \"PaymentAllocations\" WHERE \"Id\" = {allocationId}").SingleAsync());
            await tx.CommitAsync();
        }
    }

    private static DomoraDbContext CreateContext(DbContextOptions<DomoraDbContext> options, Guid organizationId) =>
        new(new DbContextOptionsBuilder<DomoraDbContext>(options).AddInterceptors(new OrganizationTransactionInterceptor(new TestOrganizationContext(organizationId))).Options);

    private sealed class TestOrganizationContext(Guid id) : IOrganizationContext
    {
        public Guid OrganizationId { get; private set; } = id;
        public void Set(Guid organizationId) => OrganizationId = organizationId;
    }

    private sealed record OrgSeed(Guid OrganizationId, Guid[] LeaseIds, Guid[] InvoiceIds, Guid[] PaymentIds, Guid[] AllocationIds);
    private sealed record LegacyIds(Guid LegacyTenantId, Guid OrganizationA, Guid OrganizationB, Guid[] LeaseIds, Guid[] InvoiceIds, Guid[] PaymentIds, Guid[] AllocationIds);
}

internal sealed class TenantMigrationFactAttribute : FactAttribute
{
    public TenantMigrationFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("DOMORA_TENANT_MIGRATION_DATABASE")) ||
            string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("DOMORA_TENANT_MIGRATION_SCENARIO")))
            Skip = "Run through scripts/with-migration-test-db.sh with an explicit up or down scenario.";
    }
}
