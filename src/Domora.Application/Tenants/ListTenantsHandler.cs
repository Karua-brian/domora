using Domora.Application.Common.Context;
using Domora.Domain.Tenants;
using Domora.Application.Common.Persistence;

namespace Domora.Application.Tenants;

public sealed class ListTenantsHandler(
    ITenantRepository tenants, 
    IOrganizationContext organization, 
    IUnitOfWork unitOfWork)
{
    public async Task<IReadOnlyList<TenantResponse>> Handle(CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var result = (await tenants.GetAllAsync(organization.OrganizationId, cancellationToken))
            .Select(x => new TenantResponse(x.Id, x.DisplayName, x.Email, x.PhoneNumber, x.CreatedAtUtc, x.ArchivedAtUtc)).ToArray();
        await transaction.CommitAsync(cancellationToken);
        return result;
    }
}
