namespace Domora.Domain.Tenants;

public interface ITenantRepository
{
    Task AddAsync(Tenant tenant, CancellationToken cancellationToken = default);
    Task<Tenant?> GetByIdAsync(Guid organizationId, Guid tenantId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Tenant>> GetAllAsync(Guid organizationId, CancellationToken cancellationToken = default);
    Task<bool> AllExistAsync(Guid organizationId, IReadOnlyCollection<Guid> tenantIds, CancellationToken cancellationToken = default);
}
