using Domora.Domain.Common.Exceptions;

namespace Domora.Domain.Leasing;

public sealed class LeaseTenant
{
    public Guid LeaseId { get; private set; }
    public Guid TenantId { get; private set; }
    public Guid OrganizationId { get; private set; }
    public DateOnly StartDate { get; private set; }
    public DateOnly? EndDate { get; private set; }
    public bool IsPrimaryBillingContact { get; private set; }
    public bool IsActive => EndDate is null;

    private LeaseTenant() { }
    internal LeaseTenant(Guid leaseId, Guid tenantId, Guid organizationId, DateOnly startDate, bool isPrimaryBillingContact)
    {
        if (leaseId == Guid.Empty || tenantId == Guid.Empty || organizationId == Guid.Empty)
            throw new DomainValidationException("Lease, tenant, and organization IDs are required.");
        LeaseId = leaseId;
        TenantId = tenantId;
        OrganizationId = organizationId;
        StartDate = startDate;
        IsPrimaryBillingContact = isPrimaryBillingContact;
    }

    public static LeaseTenant Create(Guid leaseId, Guid tenantId, Guid organizationId, DateOnly startDate, bool isPrimaryBillingContact = false) =>
        new(leaseId, tenantId, organizationId, startDate, isPrimaryBillingContact);


    internal void SetPrimary(bool value) => IsPrimaryBillingContact = value;
    internal void End(DateOnly date)
    {
        if (EndDate is not null) throw new ResourceConflictException("Tenant association has already ended.");
        if (date < StartDate) throw new DomainValidationException("Association end date cannot precede its start date.");
        EndDate = date;
    }
}
