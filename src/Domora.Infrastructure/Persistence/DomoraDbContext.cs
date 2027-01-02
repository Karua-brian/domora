using Domora.Domain.Finance;
using Domora.Domain.Leasing;
using Domora.Domain.Organizations;
using Domora.Domain.Properties;
using Domora.Domain.Units;
using Domora.Domain.Users;
using Domora.Domain.Tenants;
using Microsoft.EntityFrameworkCore;

namespace Domora.Infrastructure.Persistence;

public sealed class DomoraDbContext : DbContext
{
    public DomoraDbContext(DbContextOptions<DomoraDbContext> options) : base(options)
    {
    }

    public DbSet<User> Users => Set<User>();

    public DbSet<OrganizationMembership> OrganizationMemberships => Set<OrganizationMembership>();
    public DbSet<ManagerFinancialVisibilityGrant> ManagerFinancialVisibilityGrants => Set<ManagerFinancialVisibilityGrant>();
    public DbSet<ManagerFinancialVisibilityGrantEvent> ManagerFinancialVisibilityGrantEvents => Set<ManagerFinancialVisibilityGrantEvent>();
    
    public DbSet<Organization> Organizations => Set<Organization>();

    public DbSet<Property> Properties => Set<Property>();

    public DbSet<Unit> Units => Set<Unit>();

    public DbSet<Lease> Leases => Set<Lease>();

    public DbSet<Tenant> Tenants => Set<Tenant>();

    public DbSet<LeaseTenant> LeaseTenants => Set<LeaseTenant>();

    public DbSet<Invoice> Invoices => Set<Invoice>();

    public DbSet<Payment> Payments => Set<Payment>();

    public DbSet<PaymentAllocation> PaymentAllocations => Set<PaymentAllocation>();

    public DbSet<PaymentVoid> PaymentVoids => Set<PaymentVoid>();

    public DbSet<PaymentAllocationReversal> PaymentAllocationReversals => Set<PaymentAllocationReversal>();

    public DbSet<InvoiceVoid> InvoiceVoids => Set<InvoiceVoid>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(DomoraDbContext).Assembly);

        base.OnModelCreating(modelBuilder);
    }

    public override async Task<int> SaveChangesAsync(
        CancellationToken cancellationToken = default
    )
    {
        return await base.SaveChangesAsync(cancellationToken);
    }
}
