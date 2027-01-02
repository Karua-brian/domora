using Domora.Domain.Common.Exceptions;

namespace Domora.Domain.Organizations;

/// <summary>The current, effective financial-read grant for one Manager membership.</summary>
public sealed class ManagerFinancialVisibilityGrant
{
    public Guid Id { get; }
    public Guid OrganizationId { get; }
    public Guid MembershipId { get; }
    public Guid GrantedByUserId { get; }
    public DateTimeOffset GrantedAtUtc { get; }

    private ManagerFinancialVisibilityGrant() { }

    private ManagerFinancialVisibilityGrant(
        Guid id, Guid organizationId, Guid membershipId, Guid grantedByUserId,
        DateTimeOffset grantedAtUtc)
    {
        Id = id;
        OrganizationId = organizationId;
        MembershipId = membershipId;
        GrantedByUserId = grantedByUserId;
        GrantedAtUtc = grantedAtUtc.ToUniversalTime();
    }

    public static ManagerFinancialVisibilityGrant Create(
        OrganizationMembership membership, Guid grantedByUserId)
    {
        ArgumentNullException.ThrowIfNull(membership);
        if (membership.Role != Enums.OrganizationRole.Manager)
            throw new DomainValidationException("Financial visibility can only be granted to a Manager.");
        if (grantedByUserId == Guid.Empty)
            throw new DomainValidationException("Granting Owner identity is required.");

        return new ManagerFinancialVisibilityGrant(Guid.NewGuid(), membership.OrganizationId,
            membership.Id, grantedByUserId, DateTimeOffset.UtcNow);
    }
}

public enum ManagerFinancialVisibilityGrantAction
{
    Granted = 1,
    Revoked = 2
}

/// <summary>Durable history for a Manager financial-visibility grant or revocation.</summary>
public sealed class ManagerFinancialVisibilityGrantEvent
{
    public Guid Id { get; }
    public Guid OrganizationId { get; }
    public Guid MembershipId { get; }
    public Guid ManagerUserId { get; }
    public Guid ActorUserId { get; }
    public ManagerFinancialVisibilityGrantAction Action { get; }
    public DateTimeOffset OccurredAtUtc { get; }

    private ManagerFinancialVisibilityGrantEvent() { }

    private ManagerFinancialVisibilityGrantEvent(Guid id, Guid organizationId, Guid membershipId,
        Guid managerUserId, Guid actorUserId, ManagerFinancialVisibilityGrantAction action,
        DateTimeOffset occurredAtUtc)
    {
        Id = id;
        OrganizationId = organizationId;
        MembershipId = membershipId;
        ManagerUserId = managerUserId;
        ActorUserId = actorUserId;
        Action = action;
        OccurredAtUtc = occurredAtUtc.ToUniversalTime();
    }

    public static ManagerFinancialVisibilityGrantEvent Create(
        OrganizationMembership membership, Guid actorUserId,
        ManagerFinancialVisibilityGrantAction action)
    {
        ArgumentNullException.ThrowIfNull(membership);
        if (membership.Id == Guid.Empty || membership.OrganizationId == Guid.Empty ||
            membership.UserId == Guid.Empty || actorUserId == Guid.Empty)
            throw new DomainValidationException("Grant history identity fields are required.");
        if (!Enum.IsDefined(action))
            throw new DomainValidationException("Grant history action is invalid.");

        return new ManagerFinancialVisibilityGrantEvent(Guid.NewGuid(), membership.OrganizationId,
            membership.Id, membership.UserId, actorUserId, action, DateTimeOffset.UtcNow);
    }
}
