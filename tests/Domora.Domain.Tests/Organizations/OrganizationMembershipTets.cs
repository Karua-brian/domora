using Domora.Domain.Common.Exceptions;
using Domora.Domain.Organizations;
using Domora.Domain.Organizations.Enums;

namespace Domora.Domain.Tests.Organizations;

public sealed class OrganizationMembershipTests
{
    [Fact]
    public void Manager_can_be_created_and_changed_to_another_nonowner_role()
    {
        var membership = OrganizationMembership.Create(Guid.NewGuid(), Guid.NewGuid(), OrganizationRole.Manager);
        Assert.Equal(OrganizationRole.Manager, membership.Role);

        membership.ChangeRole(OrganizationRole.Member);
        Assert.Equal(OrganizationRole.Member, membership.Role);

        membership.ChangeRole(OrganizationRole.Manager);
        Assert.Equal(OrganizationRole.Manager, membership.Role);
    }

    [Fact]
    public void Create_should_reject_invalid_role()
    {
        // Arrange
        var userId = Guid.NewGuid();
        var organizationId = Guid.NewGuid();

        var invalidRole = (OrganizationRole)999;

        // Act
        var exception = Assert.Throws<DomainValidationException>(
            () => OrganizationMembership.Create(
                userId,
                organizationId,
                invalidRole
            )
        );

        // Assert
        Assert.Equal(
            "Organization role is invalid.",
            exception.Message
        );

    }
}
