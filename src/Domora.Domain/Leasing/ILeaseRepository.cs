namespace Domora.Domain.Leasing;

public interface ILeaseRepository
{

    Task AddAsync(
        Lease lease, 
        CancellationToken cancellationToken = default
    );

    Task<Lease?> GetByIdAsync(
        Guid id,
        CancellationToken cancellationToken = default
    );

    Task<Lease?> GetByIdForOrganizationAsync(
        Guid id,
        Guid organizationId,
        CancellationToken cancellationToken = default
    );

    Task<Lease?> GetByIdWithTenantsForOrganizationAsync(Guid id, Guid organizationId, CancellationToken cancellationToken = default);

    Task<IReadOnlyCollection<Lease>> GetActiveLeasesAsync(
        CancellationToken cancellationToken = default
    );

    Task<bool> HasActiveLeaseAsync(
        Guid unitId,
        CancellationToken cancellationToken = default
    );

    Task UpdateAsync(
        Lease lease, 
        CancellationToken cancellationToken = default
    );

}
