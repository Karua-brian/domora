using Domora.Application.Common.Context;
using Domora.Domain.Organizations;
using Domora.Domain.Organizations.Enums;
using Domora.Domain.Organizations.ValueObjects;
using Domora.Domain.Users;
using Domora.Domain.Users.ValueObjects;
using Domora.Infrastructure.Persistence;
using Domora.Infrastructure.Persistence.Interceptors;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Domora.Infrastructure.Tests.Security;

public sealed class ManagerFinancialVisibilityGrantRlsTests
{
    private sealed class TestOrganizationContext(Guid organizationId) : IOrganizationContext
    {
        public Guid OrganizationId { get; private set; } = organizationId;
        public void Set(Guid value) => OrganizationId = value;
    }

    private static DbContextOptions<DomoraDbContext> CreateOptions(Guid organizationId)
    {
        var connection = Environment.GetEnvironmentVariable("DomoraTest")
            ?? throw new InvalidOperationException("DomoraTest is not configured.");
        return new DbContextOptionsBuilder<DomoraDbContext>().UseNpgsql(connection)
            .AddInterceptors(new OrganizationTransactionInterceptor(new TestOrganizationContext(organizationId)))
            .Options;
    }

    [Fact]
    public async Task Grant_and_history_tables_are_forced_rls_scoped_and_membership_fk_is_organization_aware()
    {
        var organizationA = Organization.Register(OrganizationName.Create($"Grant RLS A {Guid.NewGuid():N}"));
        var organizationB = Organization.Register(OrganizationName.Create($"Grant RLS B {Guid.NewGuid():N}"));
        var ownerA = CreateUser();
        var managerA = CreateUser();
        var ownerB = CreateUser();
        var ownerMembershipA = OrganizationMembership.Create(ownerA.Id, organizationA.Id, OrganizationRole.Owner);
        var managerMembershipA = OrganizationMembership.Create(managerA.Id, organizationA.Id, OrganizationRole.Manager);
        var ownerMembershipB = OrganizationMembership.Create(ownerB.Id, organizationB.Id, OrganizationRole.Owner);

        await using (var seed = new DomoraDbContext(new DbContextOptionsBuilder<DomoraDbContext>()
            .UseNpgsql(Environment.GetEnvironmentVariable("DomoraTest") ?? throw new InvalidOperationException("DomoraTest is not configured."))
            .Options))
        {
            await seed.Organizations.AddRangeAsync(organizationA, organizationB);
            await seed.Users.AddRangeAsync(ownerA, managerA, ownerB);
            await seed.OrganizationMemberships.AddRangeAsync(ownerMembershipA, managerMembershipA, ownerMembershipB);
            await seed.SaveChangesAsync();
        }

        await using (var contextA = new DomoraDbContext(CreateOptions(organizationA.Id)))
        await using (var transactionA = await contextA.Database.BeginTransactionAsync())
        {
            await contextA.ManagerFinancialVisibilityGrants.AddAsync(
                ManagerFinancialVisibilityGrant.Create(managerMembershipA, ownerA.Id));
            await contextA.ManagerFinancialVisibilityGrantEvents.AddAsync(
                ManagerFinancialVisibilityGrantEvent.Create(managerMembershipA, ownerA.Id,
                    ManagerFinancialVisibilityGrantAction.Granted));
            await contextA.SaveChangesAsync();
            await transactionA.CommitAsync();
        }

        await using (var contextB = new DomoraDbContext(CreateOptions(organizationB.Id)))
        await using (var transactionB = await contextB.Database.BeginTransactionAsync())
        {
            Assert.Empty(await contextB.ManagerFinancialVisibilityGrants.ToListAsync());
            Assert.Empty(await contextB.ManagerFinancialVisibilityGrantEvents.ToListAsync());
            var forcedTables = await contextB.Database.SqlQuery<int>($"""
                SELECT count(*)::int AS "Value" FROM pg_class
                WHERE relname IN ('ManagerFinancialVisibilityGrants', 'ManagerFinancialVisibilityGrantEvents')
                  AND relrowsecurity AND relforcerowsecurity
                """).SingleAsync();
            Assert.Equal(2, forcedTables);

            var exception = await Record.ExceptionAsync(() => contextB.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO "ManagerFinancialVisibilityGrants"
                    ("Id", "OrganizationId", "MembershipId", "GrantedByUserId", "GrantedAtUtc")
                VALUES ({Guid.NewGuid()}, {organizationB.Id}, {managerMembershipA.Id}, {ownerB.Id}, {DateTimeOffset.UtcNow})
                """));
            var postgres = Assert.IsType<PostgresException>(exception);
            Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, postgres.SqlState);
            await transactionB.RollbackAsync();
        }
    }

    private static User CreateUser() => User.Register(
        UserEmail.Create($"grant-rls-{Guid.NewGuid():N}@example.com"),
        UserPassword.Create("Test-password-hash"));
}
