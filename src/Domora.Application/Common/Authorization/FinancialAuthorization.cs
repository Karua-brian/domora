using Domora.Application.Common.Context;
using Domora.Application.Common.Exceptions;
using Domora.Application.Common.Persistence;
using Domora.Domain.Organizations.Enums;

namespace Domora.Application.Common.Authorization;

public sealed class FinancialAuthorization : IOrganizationAuthorization
{
    private readonly IUserContext _userContext;
    private readonly IOrganizationContext _organizationContext;
    private readonly IOrganizationMembershipRepository _memberships;
    private readonly IManagerFinancialVisibilityGrantRepository? _visibilityGrants;

    public FinancialAuthorization(
        IUserContext userContext,
        IOrganizationContext organizationContext,
        IOrganizationMembershipRepository memberships,
        IManagerFinancialVisibilityGrantRepository? visibilityGrants = null
    )
    {
        _userContext = userContext;
        _organizationContext = organizationContext;
        _memberships = memberships;
        _visibilityGrants = visibilityGrants;
    }

    public async Task EnsureCanAsync(
        FinancialCapability capability,
        CancellationToken cancellationToken = default
    )
    {
        if (!Enum.IsDefined(capability))
            throw new ForbiddenException("Financial authorization is required.");

        Guid userId;
        try
        {
            userId = _userContext.UserId;
        }
        catch (InvalidOperationException)
        {
            throw new ForbiddenException("Financial authorization is required.");
        }

        var organizationId = _organizationContext.OrganizationId;
        if (userId == Guid.Empty || organizationId == Guid.Empty)
            throw new ForbiddenException("Financial authorization is required.");

        var membership = await _memberships.GetByUserAsync(userId, organizationId, cancellationToken);
        if (membership is null || membership.OrganizationId != organizationId || membership.UserId != userId ||
            !Enum.IsDefined(membership.Role))
            throw new ForbiddenException("You are not authorized to perform this financial operation.");

        if (membership.Role == OrganizationRole.Owner)
            return;

        var financeRoleCanPerform = capability is FinancialCapability.ReceivePayments
            or FinancialCapability.AllocatePayments
            or FinancialCapability.IssueInvoices
            or FinancialCapability.ViewFinancialRecords;

        if (membership.Role == OrganizationRole.Finance && financeRoleCanPerform)
            return;

        if (membership.Role == OrganizationRole.Manager &&
            capability == FinancialCapability.ViewFinancialRecords &&
            _visibilityGrants is not null &&
            await _visibilityGrants.HasActiveGrantAsync(organizationId, membership.Id, cancellationToken))
            return;

        throw new ForbiddenException(
            "You are not authorized to perform this financial operation."
        );
    }
}
