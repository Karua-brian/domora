using System.Net;
using System.Net.Http.Json;
using Domora.API.Tests.Infrastructure;
using Domora.Application.Common.Context;
using Domora.Domain.Organizations;
using Domora.Domain.Organizations.Enums;
using Domora.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Domora.API.Tests.Organizations;

[Collection("Domora API database")]
public sealed class ManagerFinancialVisibilityTests : IClassFixture<DomoraWebApplicationFactory>
{
    private readonly DomoraWebApplicationFactory _factory;

    public ManagerFinancialVisibilityTests(DomoraWebApplicationFactory factory) => _factory = factory;

    [Fact]
    public async Task Owner_grant_allows_financial_reads_only_and_revocation_takes_effect_immediately()
    {
        var seed = await SeedAsync();
        using var owner = CreateClient(seed.OwnerId, seed.OrganizationId);
        using var ownerWithoutOrganizationHeader = AuthenticatedClientFactory.Create(_factory, seed.OwnerId);
        using var manager = CreateClient(seed.ManagerId, seed.OrganizationId);

        Assert.Equal(HttpStatusCode.BadRequest,
            (await GrantAsync(ownerWithoutOrganizationHeader, seed.ManagerId)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await GrantAsync(owner, seed.ManagerId)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await GrantAsync(owner, seed.ManagerId)).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await manager.GetAsync("/api/finances/invoices")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await manager.PostAsJsonAsync("/api/finances/payments", new
            { amount = 10m, currency = "KES", reference = $"mgr-{Guid.NewGuid():N}" })).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await RevokeAsync(owner, seed.ManagerId)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await manager.GetAsync("/api/finances/invoices")).StatusCode);
        await AssertGrantHistoryAsync(seed.OrganizationId, seed.ManagerMembershipId,
            (ManagerFinancialVisibilityGrantAction.Granted, seed.OwnerId),
            (ManagerFinancialVisibilityGrantAction.Revoked, seed.OwnerId));
    }

    [Fact]
    public async Task Only_owner_can_grant_or_revoke_and_target_must_be_manager_in_selected_organization()
    {
        var seed = await SeedAsync();
        var other = await SeedAsync();
        using var owner = CreateClient(seed.OwnerId, seed.OrganizationId);
        using var finance = CreateClient(seed.FinanceId, seed.OrganizationId);
        using var manager = CreateClient(seed.ManagerId, seed.OrganizationId);
        using var member = CreateClient(seed.MemberId, seed.OrganizationId);

        Assert.Equal(HttpStatusCode.Forbidden, (await GrantAsync(finance, seed.ManagerId)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await RevokeAsync(finance, seed.ManagerId)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await GrantAsync(manager, seed.ManagerId)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await RevokeAsync(member, seed.ManagerId)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await GrantAsync(owner, seed.MemberId)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await GrantAsync(owner, other.ManagerId)).StatusCode);

        using var anonymous = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await GrantAsync(anonymous, seed.ManagerId)).StatusCode);
    }

    [Fact]
    public async Task Changing_manager_role_revokes_grant_and_returning_to_manager_does_not_restore_it()
    {
        var seed = await SeedAsync();
        using var owner = CreateClient(seed.OwnerId, seed.OrganizationId);
        using var manager = CreateClient(seed.ManagerId, seed.OrganizationId);

        Assert.Equal(HttpStatusCode.OK, (await GrantAsync(owner, seed.ManagerId)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await owner.PutAsJsonAsync(
            $"/api/organizations/memberships/{seed.ManagerId}/role", new { role = "Member" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await manager.GetAsync("/api/finances/invoices")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await owner.PutAsJsonAsync(
            $"/api/organizations/memberships/{seed.ManagerId}/role", new { role = "Manager" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await manager.GetAsync("/api/finances/invoices")).StatusCode);

        await AssertGrantHistoryAsync(seed.OrganizationId, seed.ManagerMembershipId,
            (ManagerFinancialVisibilityGrantAction.Granted, seed.OwnerId),
            (ManagerFinancialVisibilityGrantAction.Revoked, seed.OwnerId));
    }

    [Fact]
    public async Task Manager_removal_and_leave_revoke_access_and_preserve_history()
    {
        var seed = await SeedAsync(twoManagers: true);
        using var owner = CreateClient(seed.OwnerId, seed.OrganizationId);
        using var first = CreateClient(seed.ManagerId, seed.OrganizationId);
        using var second = CreateClient(seed.SecondManagerId!.Value, seed.OrganizationId);

        Assert.Equal(HttpStatusCode.OK, (await GrantAsync(owner, seed.ManagerId)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await GrantAsync(owner, seed.SecondManagerId.Value)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await owner.DeleteAsync(
            $"/api/organizations/memberships/{seed.ManagerId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent,
            (await second.PostAsync("/api/organizations/memberships/leave", content: null)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await first.GetAsync("/api/finances/invoices")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await second.GetAsync("/api/finances/invoices")).StatusCode);

        await AssertGrantHistoryAsync(seed.OrganizationId, seed.ManagerMembershipId,
            (ManagerFinancialVisibilityGrantAction.Granted, seed.OwnerId),
            (ManagerFinancialVisibilityGrantAction.Revoked, seed.OwnerId));
        await AssertGrantHistoryAsync(seed.OrganizationId, seed.SecondManagerMembershipId!.Value,
            (ManagerFinancialVisibilityGrantAction.Granted, seed.OwnerId),
            (ManagerFinancialVisibilityGrantAction.Revoked, seed.SecondManagerId!.Value));
    }

    [Fact]
    public async Task Manager_promoted_to_owner_loses_manager_grant_but_keeps_owner_access()
    {
        var seed = await SeedAsync();
        using var owner = CreateClient(seed.OwnerId, seed.OrganizationId);
        using var manager = CreateClient(seed.ManagerId, seed.OrganizationId);

        Assert.Equal(HttpStatusCode.OK, (await GrantAsync(owner, seed.ManagerId)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await owner.PostAsJsonAsync(
            "/api/organizations/ownership/transfer", new { newOwnerUserId = seed.ManagerId })).StatusCode);
        Assert.Equal(HttpStatusCode.OK,
            (await manager.GetAsync("/api/finances/invoices")).StatusCode);
        await AssertGrantHistoryAsync(seed.OrganizationId, seed.ManagerMembershipId,
            (ManagerFinancialVisibilityGrantAction.Granted, seed.OwnerId),
            (ManagerFinancialVisibilityGrantAction.Revoked, seed.OwnerId));
    }

    private async Task<Seeded> SeedAsync(bool twoManagers = false)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<DomoraDbContext>();
        var owner = await TestData.CreateUserAsync(db);
        var manager = await TestData.CreateUserAsync(db);
        var secondManager = twoManagers ? await TestData.CreateUserAsync(db) : null;
        var finance = await TestData.CreateUserAsync(db);
        var member = await TestData.CreateUserAsync(db);
        var organization = await TestData.CreateOrganizationAsync(db, owner.Id);
        var managerMembership = await TestData.AddMembershipAsync(db, manager.Id, organization.Id, OrganizationRole.Manager);
        OrganizationMembership? secondMembership = null;
        if (secondManager is not null)
            secondMembership = await TestData.AddMembershipAsync(db, secondManager.Id, organization.Id, OrganizationRole.Manager);
        await TestData.AddMembershipAsync(db, finance.Id, organization.Id, OrganizationRole.Finance);
        await TestData.AddMembershipAsync(db, member.Id, organization.Id, OrganizationRole.Member);
        return new Seeded(organization.Id, owner.Id, manager.Id, managerMembership.Id,
            finance.Id, member.Id, secondManager?.Id, secondMembership?.Id);
    }

    private HttpClient CreateClient(Guid userId, Guid organizationId)
    {
        var client = AuthenticatedClientFactory.Create(_factory, userId);
        client.DefaultRequestHeaders.Add("X-Organization-Id", organizationId.ToString());
        return client;
    }

    private static Task<HttpResponseMessage> GrantAsync(HttpClient client, Guid userId) =>
        client.PostAsync($"/api/organizations/memberships/{userId}/financial-visibility", content: null);

    private static Task<HttpResponseMessage> RevokeAsync(HttpClient client, Guid userId) =>
        client.DeleteAsync($"/api/organizations/memberships/{userId}/financial-visibility");

    private async Task AssertGrantHistoryAsync(Guid organizationId, Guid membershipId,
        params (ManagerFinancialVisibilityGrantAction Action, Guid ActorUserId)[] expected)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<DomoraDbContext>();
        scope.ServiceProvider.GetRequiredService<IOrganizationContext>().Set(organizationId);
        await using var transaction = await db.Database.BeginTransactionAsync();
        var events = await db.ManagerFinancialVisibilityGrantEvents
            .Where(x => x.OrganizationId == organizationId && x.MembershipId == membershipId)
            .ToListAsync();
        Assert.Equal(expected.OrderBy(x => x.Action), events
            .Select(x => (x.Action, x.ActorUserId)).OrderBy(x => x.Action));
        Assert.All(events, entry =>
        {
            Assert.NotEqual(Guid.Empty, entry.ActorUserId);
            Assert.NotEqual(default, entry.OccurredAtUtc);
        });
        await transaction.CommitAsync();
    }

    private sealed record Seeded(Guid OrganizationId, Guid OwnerId, Guid ManagerId,
        Guid ManagerMembershipId, Guid FinanceId, Guid MemberId, Guid? SecondManagerId,
        Guid? SecondManagerMembershipId);
}
