using Domora.Domain.Common;
using Domora.Domain.Common.Exceptions;
using Domora.Domain.Leasing;
using Domora.Domain.Leasing.Enums;
using Domora.Domain.Tenants;

namespace Domora.Domain.Tests.Leasing;

public sealed class TenantCoTenancyTests
{
    [Fact]
    public void Tenant_identity_is_scoped_to_an_organization_and_contact_is_not_an_identity_key()
    {
        var organizationId = Guid.NewGuid();
        var first = Tenant.Create(organizationId, "Tenant One", "same@example.test", "0712345678");
        var second = Tenant.Create(organizationId, "Tenant Two", "same@example.test", "0712345678");

        Assert.NotEqual(first.Id, second.Id);
        Assert.Equal(organizationId, first.OrganizationId);
        Assert.Equal(first.Email, second.Email);

        var legacyId = Guid.NewGuid();
        var legacyOrganizationA = Tenant.RestoreLegacy(legacyId, organizationId);
        var legacyOrganizationB = Tenant.RestoreLegacy(legacyId, Guid.NewGuid());
        Assert.Equal(legacyId, legacyOrganizationA.Id);
        Assert.Equal(legacyId, legacyOrganizationB.Id);
        Assert.NotEqual(
            legacyOrganizationA.OrganizationId,
            legacyOrganizationB.OrganizationId);
    }

    [Fact]
    public void One_tenant_can_be_associated_with_multiple_leases_in_the_same_organization()
    {
        var organizationId = Guid.NewGuid();
        var tenant = Tenant.Create(organizationId, "Tenant");
        var firstLease = Lease.Register(organizationId, Guid.NewGuid(), [tenant.Id], tenant.Id, new Money(10_000m, "KES"));
        var secondLease = Lease.Register(organizationId, Guid.NewGuid(), [tenant.Id], tenant.Id, new Money(12_000m, "KES"));

        Assert.Equal(tenant.Id, Assert.Single(firstLease.Tenants).TenantId);
        Assert.Equal(tenant.Id, Assert.Single(secondLease.Tenants).TenantId);
    }

    [Fact]
    public void Lease_supports_multiple_tenants_and_exactly_one_primary_contact()
    {
        var organizationId = Guid.NewGuid();
        var primary = Tenant.Create(organizationId, "Primary");
        var coTenant = Tenant.Create(organizationId, "Co-tenant");
        var lease = Lease.Register(organizationId, Guid.NewGuid(), [primary.Id, coTenant.Id], primary.Id, new Money(15_000m, "KES"));

        Assert.Equal(2, lease.Tenants.Count);
        Assert.Equal(primary.Id, Assert.Single(lease.Tenants.Where(x => x.IsActive && x.IsPrimaryBillingContact)).TenantId);
        Assert.Throws<ResourceConflictException>(() => lease.AddTenant(primary.Id, DateOnly.FromDateTime(DateTime.UtcNow)));

        lease.DesignatePrimaryBillingContact(coTenant.Id);

        Assert.Equal(coTenant.Id, Assert.Single(lease.Tenants.Where(x => x.IsActive && x.IsPrimaryBillingContact)).TenantId);
    }

    [Fact]
    public void Ending_primary_association_requires_replacement_and_preserves_history()
    {
        var organizationId = Guid.NewGuid();
        var primary = Tenant.Create(organizationId, "Primary");
        var coTenant = Tenant.Create(organizationId, "Co-tenant");
        var lease = Lease.Register(organizationId, Guid.NewGuid(), [primary.Id, coTenant.Id], primary.Id, new Money(15_000m, "KES"));
        var endDate = DateOnly.FromDateTime(DateTime.UtcNow);

        Assert.Throws<DomainValidationException>(() => lease.EndTenantAssociation(primary.Id, endDate));
        lease.EndTenantAssociation(primary.Id, endDate, coTenant.Id);

        var ended = Assert.Single(lease.Tenants.Where(x => x.TenantId == primary.Id));
        Assert.Equal(endDate, ended.EndDate);
        Assert.Equal(coTenant.Id, Assert.Single(lease.Tenants.Where(x => x.IsActive && x.IsPrimaryBillingContact)).TenantId);
    }

    [Fact]
    public void Ending_lease_ends_associations_without_deleting_tenant_history()
    {
        var tenant = Tenant.Create(Guid.NewGuid(), "Tenant");
        var lease = Lease.Register(tenant.OrganizationId, Guid.NewGuid(), [tenant.Id], tenant.Id, new Money(10_000m, "KES"));
        var endDate = DateOnly.FromDateTime(DateTime.UtcNow);

        lease.EndLease(endDate);

        Assert.Equal(LeaseStatus.Ended, lease.Status);
        Assert.Equal(endDate, Assert.Single(lease.Tenants).EndDate);
        Assert.Null(tenant.ArchivedAtUtc);

        tenant.Archive(DateTime.UtcNow);
        Assert.Equal(tenant.Id, Assert.Single(lease.Tenants).TenantId);
        Assert.NotNull(tenant.ArchivedAtUtc);
    }
}
