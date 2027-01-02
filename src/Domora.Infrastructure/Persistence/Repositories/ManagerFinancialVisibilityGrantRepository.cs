using Domora.Application.Common.Persistence;
using Domora.Domain.Organizations;
using Microsoft.EntityFrameworkCore;

namespace Domora.Infrastructure.Persistence.Repositories;

public sealed class ManagerFinancialVisibilityGrantRepository(DomoraDbContext dbContext)
    : IManagerFinancialVisibilityGrantRepository
{
    public Task<bool> HasActiveGrantAsync(Guid organizationId, Guid membershipId,
        CancellationToken cancellationToken) => dbContext.ManagerFinancialVisibilityGrants
        .AsNoTracking().AnyAsync(x => x.OrganizationId == organizationId &&
            x.MembershipId == membershipId, cancellationToken);

    public async Task AddGrantAsync(ManagerFinancialVisibilityGrant grant,
        CancellationToken cancellationToken) =>
        await dbContext.ManagerFinancialVisibilityGrants.AddAsync(grant, cancellationToken);

    public async Task RemoveGrantAsync(Guid organizationId, Guid membershipId,
        CancellationToken cancellationToken) => await dbContext.ManagerFinancialVisibilityGrants
        .Where(x => x.OrganizationId == organizationId && x.MembershipId == membershipId)
        .ExecuteDeleteAsync(cancellationToken);

    public async Task AddEventAsync(ManagerFinancialVisibilityGrantEvent grantEvent,
        CancellationToken cancellationToken) =>
        await dbContext.ManagerFinancialVisibilityGrantEvents.AddAsync(grantEvent, cancellationToken);
}
