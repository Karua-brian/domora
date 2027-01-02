using Domora.Domain.Organizations;
using Domora.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Domora.Infrastructure.Persistence.Configurations;

public sealed class ManagerFinancialVisibilityGrantConfiguration
    : IEntityTypeConfiguration<ManagerFinancialVisibilityGrant>
{
    public void Configure(EntityTypeBuilder<ManagerFinancialVisibilityGrant> builder)
    {
        builder.ToTable("ManagerFinancialVisibilityGrants");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.OrganizationId).IsRequired();
        builder.Property(x => x.MembershipId).IsRequired();
        builder.Property(x => x.GrantedByUserId).IsRequired();
        builder.Property(x => x.GrantedAtUtc).IsRequired();
        builder.HasIndex(x => new { x.OrganizationId, x.MembershipId }).IsUnique()
            .HasDatabaseName("UX_ManagerFinancialVisibilityGrants_OrganizationId_MembershipId");
        builder.HasOne<OrganizationMembership>().WithMany()
            .HasForeignKey(x => new { x.OrganizationId, x.MembershipId })
            .HasPrincipalKey(x => new { x.OrganizationId, x.Id })
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.GrantedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ManagerFinancialVisibilityGrantEventConfiguration
    : IEntityTypeConfiguration<ManagerFinancialVisibilityGrantEvent>
{
    public void Configure(EntityTypeBuilder<ManagerFinancialVisibilityGrantEvent> builder)
    {
        builder.ToTable("ManagerFinancialVisibilityGrantEvents", table =>
            table.HasCheckConstraint("CK_ManagerFinancialVisibilityGrantEvents_Action",
                "\"Action\" IN ('Granted', 'Revoked')"));
        builder.HasKey(x => x.Id);
        builder.Property(x => x.OrganizationId).IsRequired();
        // MembershipId is retained as historical identity after membership deletion.
        builder.Property(x => x.MembershipId).IsRequired();
        builder.Property(x => x.ManagerUserId).IsRequired();
        builder.Property(x => x.ActorUserId).IsRequired();
        builder.Property(x => x.Action).HasConversion<string>().IsRequired();
        builder.Property(x => x.OccurredAtUtc).IsRequired();
        builder.HasIndex(x => new { x.OrganizationId, x.MembershipId, x.OccurredAtUtc });
        builder.HasOne<Organization>().WithMany().HasForeignKey(x => x.OrganizationId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.ManagerUserId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<User>().WithMany().HasForeignKey(x => x.ActorUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
