using Domora.Application.Common.Context;
using Domora.Application.Common.Exceptions;
using Domora.Application.Common.Persistence;
using Domora.Domain.Common.Exceptions;
using Domora.Domain.Leasing;
using Domora.Domain.Tenants;

namespace Domora.Application.Leasing;

public sealed class LeaseTenantHandlers(ILeaseRepository leases, ITenantRepository tenants, IOrganizationContext organization, IUnitOfWork unitOfWork)
{
    public async Task<IReadOnlyList<LeaseTenantResponse>> GetAsync(Guid leaseId, CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var lease = await leases.GetByIdWithTenantsForOrganizationAsync(leaseId, organization.OrganizationId, cancellationToken)
            ?? throw new NotFoundException("Lease not found.");
        var response = lease.Tenants.Select(x => new LeaseTenantResponse(x.TenantId, x.StartDate, x.EndDate, x.IsPrimaryBillingContact)).ToArray();
        await transaction.CommitAsync(cancellationToken);
        return response;
    }

    public async Task AddAsync(Guid leaseId, Guid tenantId, DateOnly startDate, CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var lease = await leases.GetByIdWithTenantsForOrganizationAsync(leaseId, organization.OrganizationId, cancellationToken)
            ?? throw new NotFoundException("Lease not found.");
        var tenant = await tenants.GetByIdAsync(organization.OrganizationId, tenantId, cancellationToken);
        if (tenant is null || tenant.ArchivedAtUtc is not null)
            throw new NotFoundException("Tenant not found in this organization.");
        lease.AddTenant(tenantId, startDate);
        await leases.UpdateAsync(lease, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task SetPrimaryAsync(Guid leaseId, Guid tenantId, CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var lease = await leases.GetByIdWithTenantsForOrganizationAsync(leaseId, organization.OrganizationId, cancellationToken)
            ?? throw new NotFoundException("Lease not found.");
        lease.DesignatePrimaryBillingContact(tenantId);
        await leases.UpdateAsync(lease, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task EndAsync(Guid leaseId, Guid tenantId, DateOnly endDate, Guid? replacementPrimaryTenantId, CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var lease = await leases.GetByIdWithTenantsForOrganizationAsync(leaseId, organization.OrganizationId, cancellationToken)
            ?? throw new NotFoundException("Lease not found.");
        lease.EndTenantAssociation(tenantId, endDate, replacementPrimaryTenantId);
        await leases.UpdateAsync(lease, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }
}

public sealed record LeaseTenantResponse(Guid TenantId, DateOnly StartDate, DateOnly? EndDate, bool IsPrimaryBillingContact);
