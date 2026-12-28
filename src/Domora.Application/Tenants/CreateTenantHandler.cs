using Domora.Application.Common.Context;
using Domora.Domain.Common.Exceptions;
using Domora.Domain.Tenants;
using Domora.Application.Common.Persistence;

namespace Domora.Application.Tenants;

public sealed class CreateTenantHandler(
    ITenantRepository tenants, 
    IOrganizationContext organization, 
    IUnitOfWork unitOfWork)
{
    public async Task<TenantResponse> Handle(
        string displayName, 
        string? email, 
        string? phoneNumber, 
        CancellationToken cancellationToken)
    {
        if (organization.OrganizationId == Guid.Empty) 
            throw new DomainValidationException("Organization context is required.");

        var tenant = Tenant.Create(
            organization.OrganizationId, 
            displayName, 
            email, 
            phoneNumber);
            
        await tenants.AddAsync(tenant, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new(tenant.Id, tenant.DisplayName, tenant.Email, tenant.PhoneNumber, tenant.CreatedAtUtc, tenant.ArchivedAtUtc);
    }
}
