using Domora.Domain.Common;
using Domora.Domain.Leasing.Enums;
using Domora.Domain.Common.Exceptions;
using Domora.Domain.Tenants;


namespace Domora.Domain.Leasing;

public class Lease
{
    private readonly List<LeaseTenant> _tenants = [];
    public Guid Id { get; }

    public Guid UnitId { get; }

    public Guid OrganizationId { get; }

    // Retained as a compatibility projection during the tenant identity transition.
    public Guid TenantId { get; private set; }

    public IReadOnlyCollection<LeaseTenant> Tenants => _tenants.AsReadOnly();

    public DateOnly StartDate { get; } 

    public DateOnly? EndDate { get; private set;} 

    public LeaseStatus Status { get; private set;}

    public Money MonthlyRent { get; } 

    public Guid Version { get; private set; }

    private Lease()
    {
        MonthlyRent = null!;
    }

    private Lease(
        Guid id, 
        Guid unitId,
        Guid organizationId,
        Guid tenantId,
        IEnumerable<Guid> tenantIds,
        DateOnly startDate, 
        Money monthlyRent,
        LeaseStatus status
        ) 
    {
        if (id == Guid.Empty)
            throw new DomainValidationException("Lease ID is required.");

        if (unitId == Guid.Empty)
            throw new DomainValidationException("Unit ID is required.");

        if (tenantId == Guid.Empty)
            throw new DomainValidationException("Primary billing contact tenant ID is required.");

        if (organizationId == Guid.Empty && tenantIds.Any())
            throw new DomainValidationException("Organization ID is required.");

        Id = id;
        UnitId = unitId;    
        OrganizationId = organizationId;
        TenantId = organizationId == Guid.Empty ? tenantId : Guid.Empty;
        StartDate = startDate;
        MonthlyRent = monthlyRent;
        Status = status;

        
        Version = Guid.NewGuid();
        foreach (var associatedTenantId in tenantIds.Where(_ => organizationId != Guid.Empty))
            _tenants.Add(new LeaseTenant(id, associatedTenantId, organizationId, startDate, associatedTenantId == tenantId));
    }

    public static Lease Register(
        Guid organizationId,
        Guid unitId,
        IEnumerable<Guid> tenantIds,
        Guid primaryBillingContactId,
        Money monthlyRent
        )
    {
        var ids = tenantIds?.ToArray() ?? [];
        if (ids.Length == 0 || ids.Any(x => x == Guid.Empty) || ids.Distinct().Count() != ids.Length)
            throw new DomainValidationException("At least one unique tenant is required.");
        if (!ids.Contains(primaryBillingContactId))
            throw new DomainValidationException("Primary billing contact must be associated with the lease.");
        return new Lease(Guid.NewGuid(), unitId, organizationId, primaryBillingContactId, ids,
            DateOnly.FromDateTime(DateTime.UtcNow), monthlyRent, LeaseStatus.Active);
    }

    // Kept for domain/test compatibility while callers migrate to organization-scoped tenant associations.
    public static Lease Register(
        Guid unitId,
        Guid tenantId, 
        Money monthlyRent
        )
    {
        return new Lease(
            Guid.NewGuid(), 
            unitId, 
            Guid.Empty,
            tenantId, 
            [],
            DateOnly.FromDateTime(DateTime.UtcNow), 
            monthlyRent,
            LeaseStatus.Active
        );    
    }

    public void AddTenant(Guid tenantId, DateOnly startDate, bool isPrimaryBillingContact = false)
    {
        if (Status != LeaseStatus.Active)
            throw new ResourceConflictException("Tenants cannot be added to an ended lease.");
        if (tenantId == Guid.Empty || _tenants.Any(x => x.TenantId == tenantId))
            throw new ResourceConflictException("Tenant is already associated with this lease or the ID is invalid.");
        if (startDate < StartDate)
            throw new DomainValidationException("Tenant association start date cannot precede the lease start date.");
        if (_tenants.Any(x => x.IsActive) && isPrimaryBillingContact)
            throw new DomainValidationException("Change the primary billing contact using the designation operation.");
        _tenants.Add(new LeaseTenant(Id, tenantId, OrganizationId, startDate, isPrimaryBillingContact || !_tenants.Any(x => x.IsActive)));
        if (_tenants.Last().IsPrimaryBillingContact) TenantId = tenantId;
    }

    public void DesignatePrimaryBillingContact(Guid tenantId)
    {
        var association = _tenants.SingleOrDefault(x => x.TenantId == tenantId && x.IsActive)
            ?? throw new DomainValidationException("The tenant must have an active association with this lease.");
        foreach (var active in _tenants.Where(x => x.IsActive)) active.SetPrimary(false);
        association.SetPrimary(true);
        TenantId = tenantId;
    }

    public void EndTenantAssociation(Guid tenantId, DateOnly endDate, Guid? replacementPrimaryTenantId = null)
    {
        var association = _tenants.SingleOrDefault(x => x.TenantId == tenantId && x.IsActive)
            ?? throw new DomainValidationException("The tenant must have an active association with this lease.");
        if (endDate < association.StartDate)
            throw new DomainValidationException("Association end date cannot precede its start date.");
        var active = _tenants.Where(x => x.IsActive && x.TenantId != tenantId).ToArray();
        if (association.IsPrimaryBillingContact && active.Length > 0)
        {
            if (replacementPrimaryTenantId is null || active.All(x => x.TenantId != replacementPrimaryTenantId))
                throw new DomainValidationException("Ending the primary contact requires an active replacement contact.");
            foreach (var candidate in active) candidate.SetPrimary(candidate.TenantId == replacementPrimaryTenantId);
            TenantId = replacementPrimaryTenantId.Value;
        }
        else if (association.IsPrimaryBillingContact && Status == LeaseStatus.Active)
        {
            throw new DomainValidationException("An active lease must retain an active primary billing contact.");
        }
        association.End(endDate);
        if (active.Length == 0) TenantId = Guid.Empty;
    }

    public void EndLease(DateOnly endDate)
    {
        if (Status == LeaseStatus.Ended)
            throw new ResourceConflictException(
                "Lease has already ended."
            );
        
        if (endDate < StartDate)
            throw new DomainValidationException(
                "End date cannot be earlier than start date."
            );

        if (_tenants.Any(x => x.IsActive && endDate < x.StartDate))
            throw new DomainValidationException("End date cannot be earlier than an active tenant association start date.");

        Status = LeaseStatus.Ended;
        EndDate = endDate;
        foreach (var tenant in _tenants.Where(x => x.IsActive)) tenant.End(endDate);
        Version = Guid.NewGuid();
    }
}
