using Domora.Domain.Tenants;
using Microsoft.EntityFrameworkCore;

namespace Domora.Infrastructure.Persistence.Repositories;

public sealed class TenantRepository(DomoraDbContext dbContext) : ITenantRepository
{
    public Task AddAsync(Tenant tenant, CancellationToken cancellationToken = default) => dbContext.Tenants.AddAsync(tenant, cancellationToken).AsTask();

    public Task<Tenant?> GetByIdAsync(Guid organizationId, Guid tenantId, CancellationToken cancellationToken = default) =>
        dbContext.Tenants.SingleOrDefaultAsync(x => x.OrganizationId == organizationId && x.Id == tenantId, cancellationToken);

    public async Task<IReadOnlyList<Tenant>> GetAllAsync(Guid organizationId, CancellationToken cancellationToken = default) =>
        await dbContext.Tenants.Where(x => x.OrganizationId == organizationId).OrderBy(x => x.DisplayName).ToListAsync(cancellationToken);

    public async Task<bool> AllExistAsync(Guid organizationId, IReadOnlyCollection<Guid> tenantIds, CancellationToken cancellationToken = default) =>
        tenantIds.Count > 0 && await dbContext.Tenants.CountAsync(x => x.OrganizationId == organizationId && tenantIds.Contains(x.Id) && x.ArchivedAtUtc == null, cancellationToken) == tenantIds.Count;
}
