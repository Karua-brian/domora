using Domora.Application.Common.Persistence;
using Domora.Domain.Organizations;

namespace Domora.Application.Organizations;

/// <summary>Maintains the Manager-only financial visibility grant and its audit history.</summary>
public sealed class ManagerFinancialVisibilityGrantService(
    IManagerFinancialVisibilityGrantRepository grants)
{
    public Task<bool> HasActiveGrantAsync(Guid organizationId, Guid membershipId,
        CancellationToken cancellationToken) => grants.HasActiveGrantAsync(
            organizationId, membershipId, cancellationToken);

    public async Task GrantAsync(OrganizationMembership membership, Guid actorUserId,
        CancellationToken cancellationToken)
    {
        var grant = ManagerFinancialVisibilityGrant.Create(membership, actorUserId);
        if (await grants.HasActiveGrantAsync(membership.OrganizationId, membership.Id, cancellationToken))
            throw new Domora.Domain.Common.Exceptions.ResourceConflictException(
                "Manager financial visibility is already granted.");

        await grants.AddGrantAsync(grant, cancellationToken);
        await grants.AddEventAsync(ManagerFinancialVisibilityGrantEvent.Create(membership, actorUserId,
            ManagerFinancialVisibilityGrantAction.Granted), cancellationToken);
    }

    public async Task RevokeIfActiveAsync(OrganizationMembership membership, Guid actorUserId,
        CancellationToken cancellationToken)
    {
        if (!await grants.HasActiveGrantAsync(membership.OrganizationId, membership.Id, cancellationToken))
            return;

        await grants.RemoveGrantAsync(membership.OrganizationId, membership.Id, cancellationToken);
        await grants.AddEventAsync(ManagerFinancialVisibilityGrantEvent.Create(membership, actorUserId,
            ManagerFinancialVisibilityGrantAction.Revoked), cancellationToken);
    }
}
