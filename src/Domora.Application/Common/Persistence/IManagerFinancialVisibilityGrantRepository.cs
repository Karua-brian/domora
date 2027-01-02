using Domora.Domain.Organizations;

namespace Domora.Application.Common.Persistence;

public interface IManagerFinancialVisibilityGrantRepository
{
    Task<bool> HasActiveGrantAsync(Guid organizationId, Guid membershipId, CancellationToken cancellationToken);
    Task AddGrantAsync(ManagerFinancialVisibilityGrant grant, CancellationToken cancellationToken);
    Task RemoveGrantAsync(Guid organizationId, Guid membershipId, CancellationToken cancellationToken);
    Task AddEventAsync(ManagerFinancialVisibilityGrantEvent grantEvent, CancellationToken cancellationToken);
}
