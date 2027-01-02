using Domora.Application.Common.Exceptions;
using Domora.Application.Common.Persistence;
using Domora.Domain.Common.Exceptions;
using Domora.Domain.Organizations.Enums;

namespace Domora.Application.Organizations.Commands.ManageManagerFinancialVisibility;

public sealed class ManageManagerFinancialVisibilityHandler(
    OwnershipMutationGuard ownershipGuard,
    IOrganizationMembershipRepository memberships,
    ManagerFinancialVisibilityGrantService grants,
    IUnitOfWork unitOfWork)
{
    public async Task<ManagerFinancialVisibilityResponse> GrantAsync(
        Guid managerUserId, CancellationToken cancellationToken)
    {
        var caller = ownershipGuard.GetCaller();
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var owner = await ownershipGuard.LockAndRequireOwnerAsync(caller, cancellationToken);
        var membership = await GetManagerAsync(managerUserId, owner.OrganizationId, cancellationToken);
        await grants.GrantAsync(membership, owner.ActorUserId, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new ManagerFinancialVisibilityResponse(owner.OrganizationId, managerUserId, true);
    }

    public async Task<ManagerFinancialVisibilityResponse> RevokeAsync(
        Guid managerUserId, CancellationToken cancellationToken)
    {
        var caller = ownershipGuard.GetCaller();
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);
        var owner = await ownershipGuard.LockAndRequireOwnerAsync(caller, cancellationToken);
        var membership = await GetManagerAsync(managerUserId, owner.OrganizationId, cancellationToken);
        await grants.RevokeIfActiveAsync(membership, owner.ActorUserId, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new ManagerFinancialVisibilityResponse(owner.OrganizationId, managerUserId, false);
    }

    private async Task<Domora.Domain.Organizations.OrganizationMembership> GetManagerAsync(
        Guid userId, Guid organizationId, CancellationToken cancellationToken)
    {
        if (userId == Guid.Empty)
            throw new DomainValidationException("Manager user ID is required.");
        var membership = await memberships.GetByUserAsync(userId, organizationId, cancellationToken)
            ?? throw new NotFoundException("Organization membership not found.");
        if (membership.Role != OrganizationRole.Manager)
            throw new ResourceConflictException("Financial visibility grants are only available for Managers.");
        return membership;
    }
}

public sealed record ManagerFinancialVisibilityResponse(
    Guid OrganizationId, Guid UserId, bool CanViewFinancialRecords);
