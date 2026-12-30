using System.Net;
using System.Net.Http.Json;
using Domora.API.Tests.Infrastructure;
using Domora.Application.Common.Context;
using Domora.Domain.Common;
using Domora.Domain.Finance;
using Domora.Domain.Finance.Enums;
using Domora.Domain.Leasing;
using Domora.Domain.Organizations.Enums;
using Domora.Domain.Properties;
using Domora.Domain.Properties.ValueObjects;
using Domora.Domain.Tenants;
using Domora.Domain.Units;
using Domora.Domain.Units.Enums;
using Domora.Domain.Units.ValueObjects;
using Domora.Infrastructure.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace Domora.API.Tests.Finances;

[Collection("Domora API database")]
public sealed class FinancialVisibilityApiTests : IClassFixture<DomoraWebApplicationFactory>
{
    private readonly DomoraWebApplicationFactory _factory;

    public FinancialVisibilityApiTests(DomoraWebApplicationFactory factory) => _factory = factory;

    [Fact]
    public async Task Financial_visibility_endpoints_authorize_roles_and_isolate_organizations()
    {
        Guid ownerAId, financeAId, memberAId, ownerBId, organizationAId, organizationBId;
        Guid invoiceAId, invoiceBId, tenantAId, tenantBId;

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<DomoraDbContext>();
            var organizationContext = scope.ServiceProvider.GetRequiredService<IOrganizationContext>();
            var ownerA = await TestData.CreateUserAsync(db);
            var financeA = await TestData.CreateUserAsync(db);
            var memberA = await TestData.CreateUserAsync(db);
            var ownerB = await TestData.CreateUserAsync(db);
            var organizationA = await TestData.CreateOrganizationAsync(db, ownerA.Id);
            var organizationB = await TestData.CreateOrganizationAsync(db, ownerB.Id);
            await TestData.AddMembershipAsync(db, financeA.Id, organizationA.Id, OrganizationRole.Finance);
            await TestData.AddMembershipAsync(db, memberA.Id, organizationA.Id, OrganizationRole.Member);

            tenantAId = Guid.NewGuid();
            tenantBId = Guid.NewGuid();
            var (propertyA, unitA, leaseA, invoiceA) = CreateInvoice(organizationA.Id, tenantAId, "A");
            var (propertyB, unitB, leaseB, invoiceB) = CreateInvoice(organizationB.Id, tenantBId, "B");

            await SaveOrganizationGraphAsync(organizationA.Id, propertyA, unitA, leaseA, invoiceA);
            await SaveOrganizationGraphAsync(organizationB.Id, propertyB, unitB, leaseB, invoiceB);

            ownerAId = ownerA.Id;
            financeAId = financeA.Id;
            memberAId = memberA.Id;
            ownerBId = ownerB.Id;
            organizationAId = organizationA.Id;
            organizationBId = organizationB.Id;
            invoiceAId = invoiceA.Id;
            invoiceBId = invoiceB.Id;

            async Task SaveOrganizationGraphAsync(
                Guid organizationId,
                Property property,
                Unit unit,
                Lease lease,
                Invoice invoice)
            {
                organizationContext.Set(organizationId);
                await using var transaction = await db.Database.BeginTransactionAsync();
                await db.Properties.AddAsync(property);
                await db.Units.AddAsync(unit);
                await db.Leases.AddAsync(lease);
                await db.Invoices.AddAsync(invoice);
                await db.SaveChangesAsync();
                await transaction.CommitAsync();
            }
        }

        using var ownerAClient = CreateClient(ownerAId, organizationAId);
        using var financeAClient = CreateClient(financeAId, organizationAId);
        using var memberAClient = CreateClient(memberAId, organizationAId);
        using var ownerBClient = CreateClient(ownerBId, organizationBId);

        foreach (var path in VisibilityPaths)
        {
            Assert.Equal(HttpStatusCode.OK, (await ownerAClient.GetAsync(path)).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await financeAClient.GetAsync(path)).StatusCode);
            var denied = await memberAClient.GetAsync(path);
            Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);
            Assert.DoesNotContain(invoiceAId.ToString(), await denied.Content.ReadAsStringAsync());
        }

        var invoicesA = await ownerAClient.GetStringAsync(VisibilityPaths[0]);
        Assert.Contains(invoiceAId.ToString(), invoicesA);
        Assert.DoesNotContain(invoiceBId.ToString(), invoicesA);

        var balancesA = await ownerAClient.GetStringAsync(VisibilityPaths[1]);
        Assert.Contains(tenantAId.ToString(), balancesA);
        Assert.DoesNotContain(tenantBId.ToString(), balancesA);

        var arrearsA = await ownerAClient.GetStringAsync(VisibilityPaths[2]);
        Assert.Contains(invoiceAId.ToString(), arrearsA);
        Assert.DoesNotContain(invoiceBId.ToString(), arrearsA);

        var invoicesB = await ownerBClient.GetStringAsync(VisibilityPaths[0]);
        Assert.Contains(invoiceBId.ToString(), invoicesB);
        Assert.DoesNotContain(invoiceAId.ToString(), invoicesB);
    }

    [Fact]
    public async Task Lease_balances_return_one_obligation_with_separate_tenant_and_billing_contact_metadata()
    {
        Guid ownerId, financeId, memberId, ownerBId, organizationId, otherOrganizationId;
        Guid coLeaseId, singleLeaseId, endedLeaseId, otherLeaseId, brianId, peterId, formerTenantId;

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<DomoraDbContext>();
            var organizationContext = scope.ServiceProvider.GetRequiredService<IOrganizationContext>();
            var owner = await TestData.CreateUserAsync(db);
            var finance = await TestData.CreateUserAsync(db);
            var member = await TestData.CreateUserAsync(db);
            var ownerB = await TestData.CreateUserAsync(db);
            var organization = await TestData.CreateOrganizationAsync(db, owner.Id);
            var otherOrganization = await TestData.CreateOrganizationAsync(db, ownerB.Id);
            await TestData.AddMembershipAsync(db, finance.Id, organization.Id, OrganizationRole.Finance);
            await TestData.AddMembershipAsync(db, member.Id, organization.Id, OrganizationRole.Member);

            var brian = Tenant.Create(organization.Id, "Brian");
            var peter = Tenant.Create(organization.Id, "Peter");
            var formerTenant = Tenant.Create(organization.Id, "Former tenant");
            var otherTenant = Tenant.Create(otherOrganization.Id, "Other organization tenant");

            var (coProperty, coUnit, coLease) = CreateLease(
                organization.Id, "co", [brian.Id, peter.Id], brian.Id);
            var coInvoice = Invoice.Create(organization.Id, coLease.Id, InvoiceType.Rent,
                new Money(15000m, "KES"), new DateOnly(2026, 12, 1));
            var (singleProperty, singleUnit, singleLease) = CreateLease(
                organization.Id, "single", [brian.Id], brian.Id);
            var singleInvoice = Invoice.Create(organization.Id, singleLease.Id, InvoiceType.Rent,
                new Money(500m, "KES"), new DateOnly(2026, 12, 2));
            var (endedProperty, endedUnit, endedLease) = CreateLease(
                organization.Id, "ended", [formerTenant.Id], formerTenant.Id);
            endedLease.EndLease(endedLease.StartDate);
            var endedInvoice = Invoice.Create(organization.Id, endedLease.Id, InvoiceType.Rent,
                new Money(300m, "KES"), new DateOnly(2026, 12, 3));

            var (otherProperty, otherUnit, otherLease) = CreateLease(
                otherOrganization.Id, "other", [otherTenant.Id], otherTenant.Id);
            var otherInvoice = Invoice.Create(otherOrganization.Id, otherLease.Id, InvoiceType.Rent,
                new Money(900m, "KES"), new DateOnly(2026, 12, 1));

            var payment = Payment.Receive(organization.Id, new Money(5000m, "KES"), $"LEASE-BAL-{Guid.NewGuid():N}");
            payment.DeductCredit(new Money(5000m, "KES"));
            var allocation = PaymentAllocation.Allocate(organization.Id, payment.Id, coInvoice.Id,
                new Money(5000m, "KES"));

            organizationContext.Set(organization.Id);
            await using (var transaction = await db.Database.BeginTransactionAsync())
            {
                await db.Tenants.AddRangeAsync(brian, peter, formerTenant);
                await db.Properties.AddRangeAsync(coProperty, singleProperty, endedProperty);
                await db.Units.AddRangeAsync(coUnit, singleUnit, endedUnit);
                await db.Leases.AddRangeAsync(coLease, singleLease, endedLease);
                await db.Invoices.AddRangeAsync(coInvoice, singleInvoice, endedInvoice);
                await db.Payments.AddAsync(payment);
                await db.PaymentAllocations.AddAsync(allocation);
                await db.SaveChangesAsync();
                await transaction.CommitAsync();
            }

            organizationContext.Set(otherOrganization.Id);
            await using (var transaction = await db.Database.BeginTransactionAsync())
            {
                await db.Tenants.AddAsync(otherTenant);
                await db.Properties.AddAsync(otherProperty);
                await db.Units.AddAsync(otherUnit);
                await db.Leases.AddAsync(otherLease);
                await db.Invoices.AddAsync(otherInvoice);
                await db.SaveChangesAsync();
                await transaction.CommitAsync();
            }

            ownerId = owner.Id;
            financeId = finance.Id;
            memberId = member.Id;
            ownerBId = ownerB.Id;
            organizationId = organization.Id;
            otherOrganizationId = otherOrganization.Id;
            coLeaseId = coLease.Id;
            singleLeaseId = singleLease.Id;
            endedLeaseId = endedLease.Id;
            otherLeaseId = otherLease.Id;
            brianId = brian.Id;
            peterId = peter.Id;
            formerTenantId = formerTenant.Id;
        }

        using var ownerClient = CreateClient(ownerId, organizationId);
        using var financeClient = CreateClient(financeId, organizationId);
        using var memberClient = CreateClient(memberId, organizationId);
        using var ownerBClient = CreateClient(ownerBId, otherOrganizationId);
        const string path = "/api/finances/lease-balances";

        Assert.Equal(HttpStatusCode.OK, (await financeClient.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await memberClient.GetAsync(path)).StatusCode);
        var balances = await ownerClient.GetFromJsonAsync<List<LeaseBalanceApiModel>>(path);
        Assert.NotNull(balances);
        Assert.Equal(3, balances.Count);
        Assert.DoesNotContain(balances, x => x.LeaseId == otherLeaseId);

        var coBalance = Assert.Single(balances, x => x.LeaseId == coLeaseId);
        Assert.Equal(10000m, Assert.Single(coBalance.Balances, x => x.Currency == "KES").OutstandingAmount);
        Assert.Equal(brianId, coBalance.BillingContact?.TenantId);
        Assert.Equal("Brian", coBalance.BillingContact?.DisplayName);
        Assert.Equal(2, coBalance.Tenants.Count);
        Assert.Contains(coBalance.Tenants, x => x.TenantId == brianId && x.DisplayName == "Brian");
        Assert.Contains(coBalance.Tenants, x => x.TenantId == peterId && x.DisplayName == "Peter");

        var singleBalance = Assert.Single(balances, x => x.LeaseId == singleLeaseId);
        Assert.Equal(500m, Assert.Single(singleBalance.Balances).OutstandingAmount);
        Assert.Single(singleBalance.Tenants);
        Assert.Equal(brianId, singleBalance.Tenants[0].TenantId);

        var endedBalance = Assert.Single(balances, x => x.LeaseId == endedLeaseId);
        Assert.Equal(300m, Assert.Single(endedBalance.Balances).OutstandingAmount);
        Assert.Null(endedBalance.BillingContact);
        Assert.Empty(endedBalance.Tenants);
        Assert.DoesNotContain(endedBalance.Tenants, x => x.TenantId == formerTenantId);

        var otherBalances = await ownerBClient.GetFromJsonAsync<List<LeaseBalanceApiModel>>(path);
        Assert.NotNull(otherBalances);
        Assert.Equal(otherLeaseId, Assert.Single(otherBalances).LeaseId);
    }

    private static readonly string[] VisibilityPaths =
    [
        "/api/finances/invoices",
        "/api/finances/tenant-balances",
        "/api/finances/arrears",
        "/api/finances/lease-balances"
    ];

    private HttpClient CreateClient(Guid userId, Guid organizationId)
    {
        var client = AuthenticatedClientFactory.Create(_factory, userId);
        client.DefaultRequestHeaders.Add("X-Organization-Id", organizationId.ToString());
        return client;
    }

    private static (Property Property, Unit Unit, Lease Lease, Invoice Invoice) CreateInvoice(
        Guid organizationId, Guid tenantId, string key)
    {
        var property = Property.Register(organizationId, PropertyName.Create($"Visibility {key} {Guid.NewGuid():N}"));
        var unit = Unit.Register(property.Id, UnitNumber.Create($"{key}-{Guid.NewGuid():N}"), UnitType.Apartment);
        var lease = Lease.Register(unit.Id, tenantId, new Money(100m, "KES"));
        var invoice = Invoice.Create(organizationId, lease.Id, InvoiceType.Rent,
            new Money(100m, "KES"), new DateOnly(2000, 1, 1));
        return (property, unit, lease, invoice);
    }

    private static (Property Property, Unit Unit, Lease Lease) CreateLease(
        Guid organizationId, string key, Guid[] tenantIds, Guid primaryTenantId)
    {
        var property = Property.Register(organizationId, PropertyName.Create($"Lease balance {key} {Guid.NewGuid():N}"));
        var unit = Unit.Register(property.Id, UnitNumber.Create($"{key}-{Guid.NewGuid():N}"), UnitType.Apartment);
        var lease = Lease.Register(organizationId, unit.Id, tenantIds, primaryTenantId, new Money(15000m, "KES"));
        return (property, unit, lease);
    }

    private sealed record LeaseBalanceApiModel(
        Guid LeaseId,
        List<LeaseCurrencyBalanceApiModel> Balances,
        LeaseBillingContactApiModel? BillingContact,
        List<LeaseTenantApiModel> Tenants);

    private sealed record LeaseCurrencyBalanceApiModel(string Currency, decimal OutstandingAmount);
    private sealed record LeaseBillingContactApiModel(Guid TenantId, string DisplayName);
    private sealed record LeaseTenantApiModel(Guid TenantId, string DisplayName, DateOnly StartDate);
}
