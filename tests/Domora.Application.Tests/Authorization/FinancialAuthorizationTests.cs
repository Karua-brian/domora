using Domora.Application.Common.Authorization;
using Domora.Application.Common.Context;
using Domora.Application.Common.Exceptions;
using Domora.Application.Common.Persistence;
using Domora.Domain.Organizations;
using Domora.Domain.Organizations.Enums;
using Moq;

namespace Domora.Application.Tests.Authorization;

public sealed class FinancialAuthorizationTests
{
    private static readonly Guid UserId = Guid.NewGuid();
    private static readonly Guid OrganizationId = Guid.NewGuid();

    private sealed class TestContext : IUserContext, IOrganizationContext
    {
        public Guid UserId { get; } = FinancialAuthorizationTests.UserId;
        public Guid OrganizationId { get; } = FinancialAuthorizationTests.OrganizationId;
        public void Set(Guid value) => throw new NotSupportedException();
    }

    private static FinancialAuthorization CreateAuthorization(
        OrganizationRole? role, bool managerGrant, out Mock<IManagerFinancialVisibilityGrantRepository> grants)
    {
        var memberships = new Mock<IOrganizationMembershipRepository>();
        OrganizationMembership? membership = role is null
            ? null
            : OrganizationMembership.Create(UserId, OrganizationId, role.Value);
        memberships.Setup(x => x.GetByUserAsync(UserId, OrganizationId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(membership);

        grants = new Mock<IManagerFinancialVisibilityGrantRepository>();
        grants.Setup(x => x.HasActiveGrantAsync(OrganizationId, It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(managerGrant);

        return new FinancialAuthorization(new TestContext(), new TestContext(), memberships.Object, grants.Object);
    }

    public static TheoryData<FinancialCapability> AllCapabilities => new()
    {
        FinancialCapability.ViewFinancialRecords,
        FinancialCapability.IssueInvoices,
        FinancialCapability.ReceivePayments,
        FinancialCapability.AllocatePayments,
        FinancialCapability.ReversePaymentAllocations,
        FinancialCapability.VoidPayments,
        FinancialCapability.CancelInvoices
    };

    [Theory]
    [MemberData(nameof(AllCapabilities))]
    public async Task Owner_can_perform_every_financial_capability(FinancialCapability capability)
    {
        var authorization = CreateAuthorization(OrganizationRole.Owner, false, out _);
        await authorization.EnsureCanAsync(capability);
    }

    [Theory]
    [InlineData(FinancialCapability.ReceivePayments)]
    [InlineData(FinancialCapability.AllocatePayments)]
    [InlineData(FinancialCapability.IssueInvoices)]
    [InlineData(FinancialCapability.ViewFinancialRecords)]
    public async Task Finance_role_can_perform_its_four_default_capabilities(FinancialCapability capability)
    {
        var authorization = CreateAuthorization(OrganizationRole.Finance, false, out _);
        await authorization.EnsureCanAsync(capability);
    }

    [Theory]
    [InlineData(FinancialCapability.ReversePaymentAllocations)]
    [InlineData(FinancialCapability.VoidPayments)]
    [InlineData(FinancialCapability.CancelInvoices)]
    public async Task Finance_role_cannot_perform_owner_only_corrections(FinancialCapability capability)
    {
        var authorization = CreateAuthorization(OrganizationRole.Finance, false, out _);
        await Assert.ThrowsAsync<ForbiddenException>(() => authorization.EnsureCanAsync(capability));
    }

    [Theory]
    [MemberData(nameof(AllCapabilities))]
    public async Task Manager_without_grant_is_denied_every_financial_capability(FinancialCapability capability)
    {
        var authorization = CreateAuthorization(OrganizationRole.Manager, false, out _);
        await Assert.ThrowsAsync<ForbiddenException>(() => authorization.EnsureCanAsync(capability));
    }

    [Theory]
    [InlineData(FinancialCapability.ReceivePayments)]
    [InlineData(FinancialCapability.AllocatePayments)]
    [InlineData(FinancialCapability.IssueInvoices)]
    [InlineData(FinancialCapability.ReversePaymentAllocations)]
    [InlineData(FinancialCapability.VoidPayments)]
    [InlineData(FinancialCapability.CancelInvoices)]
    public async Task Manager_visibility_grant_does_not_grant_mutation_capabilities(FinancialCapability capability)
    {
        var authorization = CreateAuthorization(OrganizationRole.Manager, true, out _);
        await Assert.ThrowsAsync<ForbiddenException>(() => authorization.EnsureCanAsync(capability));
    }

    [Fact]
    public async Task Manager_with_grant_can_view_financial_records_only()
    {
        var authorization = CreateAuthorization(OrganizationRole.Manager, true, out var grants);
        await authorization.EnsureCanAsync(FinancialCapability.ViewFinancialRecords);
        grants.Verify(x => x.HasActiveGrantAsync(OrganizationId, It.IsAny<Guid>(), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Theory]
    [MemberData(nameof(AllCapabilities))]
    public async Task Member_is_denied_every_financial_capability(FinancialCapability capability)
    {
        var authorization = CreateAuthorization(OrganizationRole.Member, false, out _);
        await Assert.ThrowsAsync<ForbiddenException>(() => authorization.EnsureCanAsync(capability));
    }

    [Fact]
    public async Task Nonmember_is_denied_for_selected_organization()
    {
        var authorization = CreateAuthorization(null, false, out _);
        await Assert.ThrowsAsync<ForbiddenException>(() =>
            authorization.EnsureCanAsync(FinancialCapability.ReceivePayments));
    }

    [Fact]
    public async Task Unknown_capability_is_denied()
    {
        var authorization = CreateAuthorization(OrganizationRole.Owner, false, out _);
        await Assert.ThrowsAsync<ForbiddenException>(() => authorization.EnsureCanAsync((FinancialCapability)999));
    }
}
