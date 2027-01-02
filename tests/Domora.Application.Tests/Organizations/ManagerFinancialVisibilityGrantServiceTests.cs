using Domora.Application.Common.Persistence;
using Domora.Application.Organizations;
using Domora.Domain.Common.Exceptions;
using Domora.Domain.Organizations;
using Domora.Domain.Organizations.Enums;
using Moq;

namespace Domora.Application.Tests.Organizations;

public sealed class ManagerFinancialVisibilityGrantServiceTests
{
    [Fact]
    public async Task Grant_records_actor_and_utc_time_and_duplicate_is_rejected()
    {
        var manager = OrganizationMembership.Create(Guid.NewGuid(), Guid.NewGuid(), OrganizationRole.Manager);
        var actor = Guid.NewGuid();
        var active = false;
        ManagerFinancialVisibilityGrant? savedGrant = null;
        ManagerFinancialVisibilityGrantEvent? savedEvent = null;
        var repository = new Mock<IManagerFinancialVisibilityGrantRepository>();
        repository.Setup(x => x.HasActiveGrantAsync(manager.OrganizationId, manager.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => active);
        repository.Setup(x => x.AddGrantAsync(It.IsAny<ManagerFinancialVisibilityGrant>(), It.IsAny<CancellationToken>()))
            .Callback<ManagerFinancialVisibilityGrant, CancellationToken>((grant, _) => { active = true; savedGrant = grant; })
            .Returns(Task.CompletedTask);
        repository.Setup(x => x.AddEventAsync(It.IsAny<ManagerFinancialVisibilityGrantEvent>(), It.IsAny<CancellationToken>()))
            .Callback<ManagerFinancialVisibilityGrantEvent, CancellationToken>((entry, _) => savedEvent = entry)
            .Returns(Task.CompletedTask);

        var service = new ManagerFinancialVisibilityGrantService(repository.Object);
        await service.GrantAsync(manager, actor, CancellationToken.None);

        Assert.NotNull(savedGrant);
        Assert.Equal(manager.Id, savedGrant.MembershipId);
        Assert.Equal(manager.OrganizationId, savedGrant.OrganizationId);
        Assert.Equal(actor, savedGrant.GrantedByUserId);
        Assert.NotEqual(default, savedGrant.GrantedAtUtc);
        Assert.Equal(ManagerFinancialVisibilityGrantAction.Granted, savedEvent?.Action);
        Assert.Equal(actor, savedEvent?.ActorUserId);

        await Assert.ThrowsAsync<ResourceConflictException>(() =>
            service.GrantAsync(manager, actor, CancellationToken.None));
    }

    [Fact]
    public async Task Revoke_removes_effective_grant_and_records_revocation_actor_and_time_once()
    {
        var manager = OrganizationMembership.Create(Guid.NewGuid(), Guid.NewGuid(), OrganizationRole.Manager);
        var actor = Guid.NewGuid();
        var active = true;
        var events = new List<ManagerFinancialVisibilityGrantEvent>();
        var repository = new Mock<IManagerFinancialVisibilityGrantRepository>();
        repository.Setup(x => x.HasActiveGrantAsync(manager.OrganizationId, manager.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => active);
        repository.Setup(x => x.RemoveGrantAsync(manager.OrganizationId, manager.Id, It.IsAny<CancellationToken>()))
            .Callback(() => active = false).Returns(Task.CompletedTask);
        repository.Setup(x => x.AddEventAsync(It.IsAny<ManagerFinancialVisibilityGrantEvent>(), It.IsAny<CancellationToken>()))
            .Callback<ManagerFinancialVisibilityGrantEvent, CancellationToken>((entry, _) => events.Add(entry))
            .Returns(Task.CompletedTask);

        var service = new ManagerFinancialVisibilityGrantService(repository.Object);
        await service.RevokeIfActiveAsync(manager, actor, CancellationToken.None);
        await service.RevokeIfActiveAsync(manager, actor, CancellationToken.None);

        Assert.False(active);
        var revoked = Assert.Single(events);
        Assert.Equal(ManagerFinancialVisibilityGrantAction.Revoked, revoked.Action);
        Assert.Equal(actor, revoked.ActorUserId);
        Assert.NotEqual(default, revoked.OccurredAtUtc);
    }
}
