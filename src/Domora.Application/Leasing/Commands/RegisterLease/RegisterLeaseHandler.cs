using Domora.Application.Common.Exceptions;
using Domora.Application.Common.Persistence;
using Domora.Domain.Common.Exceptions;
using Domora.Domain.Leasing;
using Domora.Domain.Leasing.Enums;
using Domora.Domain.Units;
using Domora.Domain.Tenants;
using Domora.Application.Common.Context;

namespace Domora.Application.Leasing.Commands.RegisterLease;

public sealed class RegisterLeaseHandler
{
    private readonly ILeaseRepository _leaseRepository;
    
    private readonly IUnitRepository _unitRepository;

    private readonly IUnitOfWork _unitOfWork;
    private readonly ITenantRepository? _tenantRepository;
    private readonly IOrganizationContext? _organizationContext;


    public RegisterLeaseHandler(
        ILeaseRepository leaseRepository,
        IUnitRepository unitRepository,
        IUnitOfWork unitOfWork,
        ITenantRepository? tenantRepository = null,
        IOrganizationContext? organizationContext = null
        )
    {
        _leaseRepository = leaseRepository;
        _unitRepository = unitRepository;
        _unitOfWork = unitOfWork;
        _tenantRepository = tenantRepository;
        _organizationContext = organizationContext;
    }

    public async Task<RegisterLeaseResponse> Handle(
        RegisterLeaseCommand command, 
        CancellationToken cancellationToken
        )
    {
        await using var transaction = 
            await _unitOfWork.BeginTransactionAsync(
                cancellationToken
            );

        var unit = await _unitRepository.GetByIdAsync(
            command.UnitId,
            cancellationToken
        );
        if (unit is null)
            throw new NotFoundException(
                "Unit not found."
            );

        // Prevent overlapping double-leasing
        var isAlreadyLeased = await _leaseRepository.HasActiveLeaseAsync(
            unit.Id,
            cancellationToken
        );

        if (isAlreadyLeased)
            throw new ResourceConflictException(
                "Unit is already leased."
            );

        unit.Occupy(); 

        Lease lease;
        if (_tenantRepository is not null && _organizationContext is not null)
        {
            var organizationId = _organizationContext.OrganizationId;
            if (command.IsLegacySingleTenantRequest && command.TenantIds.Count == 1 && command.TenantIds[0] != Guid.Empty)
            {
                var legacyTenant = await _tenantRepository.GetByIdAsync(organizationId, command.TenantIds[0], cancellationToken);
                if (legacyTenant is null)
                    await _tenantRepository.AddAsync(Tenant.RestoreLegacy(command.TenantIds[0], organizationId), cancellationToken);
                else if (legacyTenant.ArchivedAtUtc is not null)
                    throw new NotFoundException("Tenant is not available for a new lease.");
            }
            else if (!await _tenantRepository.AllExistAsync(organizationId, command.TenantIds, cancellationToken))
            {
                throw new NotFoundException("One or more tenants were not found in this organization.");
            }
            lease = Lease.Register(organizationId, unit.Id, command.TenantIds, command.PrimaryBillingContactId, command.MonthlyRent);
        }
        else
        {
            lease = Lease.Register(unit.Id, command.PrimaryBillingContactId, command.MonthlyRent);
        }
        await _leaseRepository.AddAsync(
            lease, 
            cancellationToken
        );

        await _unitRepository.UpdateAsync(
            unit,
            cancellationToken
        );

        try 
        {
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (ResourceConflictException ex)
        {
            throw new ConcurrencyException(
                "The unit was leased by another operation before this registration completed.",
                ex
            );
        }

        await transaction.CommitAsync();

        return new RegisterLeaseResponse(
            lease.Id,
            lease.UnitId,
            command.PrimaryBillingContactId,
            command.TenantIds.ToArray(),
            lease.StartDate,
            lease.MonthlyRent.Amount,
            lease.MonthlyRent.Currency,
            lease.Status,
            lease.Version
        );

    } 
}
