using Domora.Domain.Leasing;
using Domora.Domain.Tenants;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Domora.Infrastructure.Persistence.Configurations;

public sealed class LeaseTenantConfiguration : IEntityTypeConfiguration<LeaseTenant>
{
    public void Configure(EntityTypeBuilder<LeaseTenant> builder)
    {
        builder.ToTable("LeaseTenants");
        builder.HasKey(x => new { x.OrganizationId, x.LeaseId, x.TenantId });
        builder.Property(x => x.StartDate).IsRequired();
        builder.Property(x => x.IsPrimaryBillingContact).IsRequired();
        builder.HasIndex(x => new { x.OrganizationId, x.LeaseId, x.EndDate });
        builder.HasIndex(x => new { x.OrganizationId, x.TenantId });
        builder.HasOne<Tenant>().WithMany().HasForeignKey(x => new { x.OrganizationId, x.TenantId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Lease>().WithMany(x => x.Tenants).HasForeignKey(x => new { x.OrganizationId, x.LeaseId }).HasPrincipalKey(x => new { x.OrganizationId, x.Id }).OnDelete(DeleteBehavior.Restrict);
    }
}
