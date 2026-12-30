using Domora.Domain.Common;
using Domora.Domain.Finance;
using Domora.Domain.Finance.Enums;
using Domora.Domain.Leasing;
using Domora.Domain.Properties;
using Domora.Domain.Properties.ValueObjects;
using Domora.Domain.Tenants;
using Domora.Domain.Units;
using Domora.Domain.Units.Enums;
using Domora.Domain.Units.ValueObjects;
using Domora.Infrastructure.Persistence;
using Domora.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;

namespace Domora.Infrastructure.Tests.Finance;

public sealed class FinancialVisibilityReadRepositoryTests
{
    [Fact]
    public async Task Invoice_balances_use_only_active_payment_allocations_and_scope_by_organization()
    {
        var options = new DbContextOptionsBuilder<DomoraDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        await using var db = new DomoraDbContext(options);

        var organizationId = Guid.NewGuid();
        var otherOrganizationId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var property = Property.Register(organizationId, PropertyName.Create("Property"));
        var unit = Unit.Register(property.Id, UnitNumber.Create("101"), UnitType.Apartment);
        var lease = Lease.Register(unit.Id, tenantId, new Money(100m, "KES"));
        var unpaid = Invoice.Create(organizationId, lease.Id, InvoiceType.Rent,
            new Money(100m, "KES"), new DateOnly(2026, 1, 1));
        var partial = Invoice.Create(organizationId, lease.Id, InvoiceType.Garbage,
            new Money(200m, "KES"), new DateOnly(2026, 1, 2));
        var paid = Invoice.Create(organizationId, lease.Id, InvoiceType.Water,
            new Money(300m, "KES"), new DateOnly(2026, 1, 3));
        var voidedAllocation = Invoice.Create(organizationId, lease.Id, InvoiceType.Garbage,
            new Money(80m, "KES"), new DateOnly(2026, 1, 4));
        var crossOrganizationInvoice = Invoice.Create(otherOrganizationId, lease.Id,
            InvoiceType.Rent, new Money(900m, "KES"), new DateOnly(2026, 1, 5));

        var activePayment = Payment.Receive(organizationId, new Money(500m, "KES"), "active");
        var voidedPayment = Payment.Receive(organizationId, new Money(50m, "KES"), "voided");
        voidedPayment.Void();

        await db.Properties.AddAsync(property);
        await db.Units.AddAsync(unit);
        await db.Leases.AddAsync(lease);
        await db.Invoices.AddRangeAsync(unpaid, partial, paid, voidedAllocation, crossOrganizationInvoice);
        await db.Payments.AddRangeAsync(activePayment, voidedPayment);
        await db.PaymentAllocations.AddRangeAsync(
            PaymentAllocation.Allocate(organizationId, activePayment.Id, partial.Id, new Money(75m, "KES")),
            PaymentAllocation.Allocate(organizationId, activePayment.Id, paid.Id, new Money(300m, "KES")),
            PaymentAllocation.Allocate(organizationId, voidedPayment.Id, voidedAllocation.Id, new Money(50m, "KES")));
        await db.SaveChangesAsync();

        var results = await new FinancialVisibilityReadRepository(db)
            .GetInvoicesAsync(organizationId, CancellationToken.None);

        Assert.Equal(4, results.Count);
        Assert.Equal(100m, Assert.Single(results, x => x.InvoiceId == unpaid.Id).OutstandingBalance);
        Assert.Equal(125m, Assert.Single(results, x => x.InvoiceId == partial.Id).OutstandingBalance);
        Assert.Equal(0m, Assert.Single(results, x => x.InvoiceId == paid.Id).OutstandingBalance);
        Assert.Equal(80m, Assert.Single(results, x => x.InvoiceId == voidedAllocation.Id).OutstandingBalance);
        Assert.DoesNotContain(results, x => x.InvoiceId == crossOrganizationInvoice.Id);
    }

    [Fact]
    public async Task Lease_balances_are_aggregated_once_with_active_tenants_and_currency_correct_effective_outstanding()
    {
        var options = new DbContextOptionsBuilder<DomoraDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        await using var db = new DomoraDbContext(options);

        var organizationId = Guid.NewGuid();
        var otherOrganizationId = Guid.NewGuid();
        var primaryTenant = Tenant.Create(organizationId, "Brian");
        var coTenant = Tenant.Create(organizationId, "Peter");
        var formerTenant = Tenant.Create(organizationId, "Former tenant");
        var otherTenant = Tenant.Create(otherOrganizationId, "Other organization tenant");

        var (coProperty, coUnit, coLease) = CreateLease(organizationId, "co", [primaryTenant.Id, coTenant.Id], primaryTenant.Id, "KES");
        var partialInvoice = Invoice.Create(organizationId, coLease.Id, InvoiceType.Rent,
            new Money(1000m, "KES"), new DateOnly(2026, 1, 1));
        var otherCurrencyInvoice = Invoice.Create(organizationId, coLease.Id, InvoiceType.Water,
            new Money(100m, "USD"), new DateOnly(2026, 1, 2));
        var reversedInvoice = Invoice.Create(organizationId, coLease.Id, InvoiceType.Garbage,
            new Money(200m, "KES"), new DateOnly(2026, 1, 3));
        var voidedInvoice = Invoice.Create(organizationId, coLease.Id, InvoiceType.Garbage,
            new Money(80m, "KES"), new DateOnly(2026, 1, 4));
        voidedInvoice.Void(new Money(0m, "KES"));

        var (singleProperty, singleUnit, singleLease) = CreateLease(
            organizationId, "single", [primaryTenant.Id], primaryTenant.Id, "KES");
        var singleInvoice = Invoice.Create(organizationId, singleLease.Id, InvoiceType.Rent,
            new Money(500m, "KES"), new DateOnly(2026, 2, 1));

        var (endedProperty, endedUnit, endedLease) = CreateLease(
            organizationId, "ended", [formerTenant.Id], formerTenant.Id, "KES");
        endedLease.EndLease(endedLease.StartDate);
        var endedLeaseInvoice = Invoice.Create(organizationId, endedLease.Id, InvoiceType.Rent,
            new Money(300m, "KES"), new DateOnly(2026, 3, 1));

        var (otherProperty, otherUnit, otherLease) = CreateLease(
            otherOrganizationId, "other", [otherTenant.Id], otherTenant.Id, "KES");
        var otherInvoice = Invoice.Create(otherOrganizationId, otherLease.Id, InvoiceType.Rent,
            new Money(900m, "KES"), new DateOnly(2026, 1, 1));

        var partialPayment = Payment.Receive(organizationId, new Money(250m, "KES"), "partial");
        var partialAllocation = PaymentAllocation.Allocate(organizationId, partialPayment.Id,
            partialInvoice.Id, new Money(250m, "KES"));
        var reversedPayment = Payment.Receive(organizationId, new Money(50m, "KES"), "reversed");
        var reversedAllocation = PaymentAllocation.Allocate(organizationId, reversedPayment.Id,
            reversedInvoice.Id, new Money(50m, "KES"));
        var reversal = PaymentAllocationReversal.Create(reversedAllocation, "Wrong invoice", Guid.NewGuid());

        await db.Tenants.AddRangeAsync(primaryTenant, coTenant, formerTenant, otherTenant);
        await db.Properties.AddRangeAsync(coProperty, singleProperty, endedProperty, otherProperty);
        await db.Units.AddRangeAsync(coUnit, singleUnit, endedUnit, otherUnit);
        await db.Leases.AddRangeAsync(coLease, singleLease, endedLease, otherLease);
        await db.Invoices.AddRangeAsync(partialInvoice, otherCurrencyInvoice, reversedInvoice,
            voidedInvoice, singleInvoice, endedLeaseInvoice, otherInvoice);
        await db.Payments.AddRangeAsync(partialPayment, reversedPayment);
        await db.PaymentAllocations.AddRangeAsync(partialAllocation, reversedAllocation);
        await db.PaymentAllocationReversals.AddAsync(reversal);
        await db.SaveChangesAsync();

        var balances = await new FinancialVisibilityReadRepository(db)
            .GetLeaseBalancesAsync(organizationId, CancellationToken.None);

        Assert.Equal(3, balances.Count);
        var coBalance = Assert.Single(balances, x => x.LeaseId == coLease.Id);
        Assert.Equal(2, coBalance.Tenants.Count);
        Assert.Contains(coBalance.Tenants, x => x.TenantId == primaryTenant.Id && x.DisplayName == "Brian");
        Assert.Contains(coBalance.Tenants, x => x.TenantId == coTenant.Id && x.DisplayName == "Peter");
        Assert.Equal(primaryTenant.Id, coBalance.BillingContact?.TenantId);
        Assert.Equal("Brian", coBalance.BillingContact?.DisplayName);
        Assert.Equal(950m, Assert.Single(coBalance.Balances, x => x.Currency == "KES").OutstandingAmount);
        Assert.Equal(100m, Assert.Single(coBalance.Balances, x => x.Currency == "USD").OutstandingAmount);

        var secondLeaseBalance = Assert.Single(balances, x => x.LeaseId == singleLease.Id);
        Assert.Equal(500m, Assert.Single(secondLeaseBalance.Balances).OutstandingAmount);
        Assert.Single(secondLeaseBalance.Tenants);
        Assert.Equal(primaryTenant.Id, secondLeaseBalance.Tenants[0].TenantId);

        var endedLeaseBalance = Assert.Single(balances, x => x.LeaseId == endedLease.Id);
        Assert.Equal(300m, Assert.Single(endedLeaseBalance.Balances).OutstandingAmount);
        Assert.Null(endedLeaseBalance.BillingContact);
        Assert.Empty(endedLeaseBalance.Tenants);
        Assert.DoesNotContain(balances, x => x.LeaseId == otherLease.Id);
    }

    private static (Property Property, Unit Unit, Lease Lease) CreateLease(
        Guid organizationId, string key, Guid[] tenantIds, Guid primaryTenantId, string currency)
    {
        var property = Property.Register(organizationId, PropertyName.Create($"{key} {Guid.NewGuid():N}"));
        var unit = Unit.Register(property.Id, UnitNumber.Create($"{key}-{Guid.NewGuid():N}"), UnitType.Apartment);
        var lease = Lease.Register(organizationId, unit.Id, tenantIds, primaryTenantId,
            new Money(1000m, currency));
        return (property, unit, lease);
    }
}
