using Domora.Domain.Organizations;
using Domora.Domain.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Domora.Infrastructure.Persistence.Configurations;

public sealed class OrganizationMembershipConfiguration : IEntityTypeConfiguration<OrganizationMembership>
{
    public void Configure(EntityTypeBuilder<OrganizationMembership> builder)
    {
        builder.ToTable("OrganizationMemberships", table =>
            table.HasCheckConstraint(
                "CK_OrganizationMemberships_Role",
                "\"Role\" IN ('Owner', 'Manager', 'Member', 'Finance')"));
        
        builder.HasKey(m => m.Id);
        builder.HasAlternateKey(m => new { m.OrganizationId, m.Id })
            .HasName("AK_OrganizationMemberships_OrganizationId_Id");

        builder.Property(m => m.UserId)
            .IsRequired();

        builder.Property(m => m.OrganizationId)
            .IsRequired();

        builder.Property(m => m.Role)
            .HasConversion<string>()
            .IsRequired();

        builder.HasIndex(m => new
        {
            m.UserId,
            m.OrganizationId
        })
        .IsUnique();

        builder.HasIndex(m => m.OrganizationId)
            .HasDatabaseName("IX_OrganizationMemberships_OrganizationId");

        builder.HasIndex(
                m => m.OrganizationId,
                "IX_OrganizationMemberships_OrganizationId_Owner")
            .IsUnique()
            .HasDatabaseName("IX_OrganizationMemberships_OrganizationId_Owner")
            .HasFilter("\"Role\" = 'Owner'");

        builder.HasOne<User>()
            .WithMany()
            .HasForeignKey(m => m.UserId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Organization>()
            .WithMany()
            .HasForeignKey(m => m.OrganizationId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
