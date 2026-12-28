using Domora.Application.Common.Context;
using Domora.Domain.Common;
using Domora.Domain.Leasing;
using Domora.Domain.Organizations;
using Domora.Domain.Organizations.ValueObjects;
using Domora.Domain.Properties;
using Domora.Domain.Properties.ValueObjects;
using Domora.Domain.Tenants;
using Domora.Domain.Units;
using Domora.Domain.Units.Enums;
using Domora.Domain.Units.ValueObjects;
using Domora.Infrastructure.Persistence;
using Domora.Infrastructure.Persistence.Interceptors;
using Microsoft.EntityFrameworkCore;

namespace Domora.Infrastructure.Tests.Security;

public sealed class TenantRowLevelSecurityTests
{
    private readonly string _connectionString = Environment.GetEnvironmentVariable("DomoraTest")
        ?? throw new InvalidOperationException("DomoraTest connection string is not configured.");

    private DomoraDbContext CreateContext(Guid organizationId)
    {
        var context = new TestOrganizationContext(organizationId);
        var options = new DbContextOptionsBuilder<DomoraDbContext>()
            .UseNpgsql(_connectionString)
            .AddInterceptors(new OrganizationTransactionInterceptor(context))
            .Options;
        return new DomoraDbContext(options);
    }

    [Fact]
    public async Task Tenant_and_lease_associations_are_visible_only_to_their_organization()
    {
        var data = await SeedAsync();

        await using var own = CreateContext(data.OrganizationId);
        await using var ownTransaction = await own.Database.BeginTransactionAsync();
        Assert.NotNull(await own.Tenants.SingleOrDefaultAsync(x => x.Id == data.TenantId));
        Assert.Single(await own.LeaseTenants.Where(x => x.LeaseId == data.LeaseId).ToListAsync());

        await using var foreign = CreateContext(Guid.NewGuid());
        await using var foreignTransaction = await foreign.Database.BeginTransactionAsync();
        Assert.Null(await foreign.Tenants.SingleOrDefaultAsync(x => x.Id == data.TenantId));
        Assert.Empty(await foreign.LeaseTenants.Where(x => x.LeaseId == data.LeaseId).ToListAsync());
    }

    [Fact]
    public async Task Composite_relationship_rejects_cross_organization_tenant_association()
    {
        var local = await SeedAsync();
        var foreign = await SeedAsync();
        var badAssociation = LeaseTenant.Create(local.LeaseId, foreign.TenantId, local.OrganizationId, DateOnly.FromDateTime(DateTime.UtcNow));

        await using var context = CreateContext(local.OrganizationId);
        await using var transaction = await context.Database.BeginTransactionAsync();
        await context.LeaseTenants.AddAsync(badAssociation);
        var exception = await Record.ExceptionAsync(() => context.SaveChangesAsync());

        Assert.NotNull(exception);
    }

    private async Task<(Guid OrganizationId, Guid TenantId, Guid LeaseId)> SeedAsync()
    {
        var organization = Organization.Register(OrganizationName.Create($"Tenant RLS {Guid.NewGuid():N}"));
        var property = Property.Register(organization.Id, PropertyName.Create($"Tenant RLS Property {Guid.NewGuid():N}"));
        var unit = Unit.Register(property.Id, UnitNumber.Create($"TENANT-{Guid.NewGuid():N}"), UnitType.Apartment);
        var tenant = Tenant.Create(organization.Id, "Tenant");
        var lease = Lease.Register(organization.Id, unit.Id, [tenant.Id], tenant.Id, new Money(10_000m, "KES"));

        await using var context = CreateContext(organization.Id);
        await using var transaction = await context.Database.BeginTransactionAsync();
        await context.Organizations.AddAsync(organization);
        await TestOrganizationData.AddOwnerAsync(context, organization);
        await context.Properties.AddAsync(property);
        await context.Units.AddAsync(unit);
        await context.Tenants.AddAsync(tenant);
        await context.Leases.AddAsync(lease);
        await context.SaveChangesAsync();
        await transaction.CommitAsync();
        return (organization.Id, tenant.Id, lease.Id);
    }

    private sealed class TestOrganizationContext(Guid organizationId) : IOrganizationContext
    {
        public Guid OrganizationId { get; private set; } = organizationId;
        public void Set(Guid id) => OrganizationId = id;
    }
}
