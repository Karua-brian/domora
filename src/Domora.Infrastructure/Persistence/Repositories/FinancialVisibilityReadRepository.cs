using Domora.Application.Finance.Queries.FinancialVisibility;
using Domora.Domain.Finance.Enums;
using Domora.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Domora.Infrastructure.Persistence.Repositories;

public sealed class FinancialVisibilityReadRepository(DomoraDbContext dbContext)
    : IFinancialVisibilityReadRepository
{
    public async Task<IReadOnlyList<InvoiceBalanceReadModel>> GetInvoicesAsync(
        Guid organizationId,
        CancellationToken cancellationToken)
    {
        var rows = await (
            from invoice in dbContext.Invoices.AsNoTracking()
            where invoice.OrganizationId == organizationId
            join lease in dbContext.Leases.AsNoTracking() on invoice.LeaseId equals lease.Id
            join unit in dbContext.Units.AsNoTracking() on lease.UnitId equals unit.Id
            join property in dbContext.Properties.AsNoTracking() on unit.PropertyId equals property.Id
            where property.OrganizationId == organizationId
            select new
            {
                InvoiceId = invoice.Id, invoice.LeaseId, TenantId = dbContext.LeaseTenants
                    .Where(x => x.OrganizationId == organizationId && x.LeaseId == lease.Id && x.IsPrimaryBillingContact)
                    .OrderByDescending(x => x.EndDate == null).ThenByDescending(x => x.StartDate)
                    .Select(x => (Guid?)x.TenantId).FirstOrDefault() ?? lease.TenantId, UnitId = unit.Id,
                unit.PropertyId, invoice.Amount.Amount, invoice.Amount.Currency,
                invoice.DueDate, invoice.Status,
                Allocated = (dbContext.PaymentAllocations.AsNoTracking()
                    .Where(a => a.OrganizationId == organizationId && a.InvoiceId == invoice.Id)
                    .Where(a => dbContext.Payments.Any(p => p.OrganizationId == organizationId &&
                        p.Id == a.PaymentId && p.Status == PaymentStatus.Active))
                    .Sum(a => (decimal?)a.AllocateAmount.Amount) ?? 0m)
                    - (dbContext.PaymentAllocationReversals.AsNoTracking()
                        .Where(r => r.OrganizationId == organizationId &&
                            dbContext.PaymentAllocations.Any(a => a.OrganizationId == organizationId &&
                                a.Id == r.PaymentAllocationId && a.InvoiceId == invoice.Id) &&
                            dbContext.Payments.Any(p => p.OrganizationId == organizationId &&
                                p.Id == dbContext.PaymentAllocations.Where(a => a.OrganizationId == organizationId &&
                                    a.Id == r.PaymentAllocationId).Select(a => a.PaymentId).FirstOrDefault() &&
                                p.Status == PaymentStatus.Active))
                        .Sum(r => (decimal?)r.Amount.Amount) ?? 0m)
            }).ToListAsync(cancellationToken);

        var invoiceIds = rows.Select(x => x.InvoiceId).ToArray();
        var cancellations = await dbContext.InvoiceVoids.AsNoTracking()
            .Where(x => x.OrganizationId == organizationId && invoiceIds.Contains(x.InvoiceId))
            .ToDictionaryAsync(x => x.InvoiceId, cancellationToken);

        return rows.Select(row => new InvoiceBalanceReadModel(
            row.InvoiceId, row.LeaseId, row.TenantId, row.UnitId, row.PropertyId,
            row.Amount, row.Currency, row.DueDate, row.Status,
            row.Status == InvoiceStatus.Voided ? 0m : Math.Max(0m, row.Allocated),
            row.Status == InvoiceStatus.Voided ? 0m : Math.Max(0m, row.Amount - row.Allocated),
            cancellations.GetValueOrDefault(row.InvoiceId)?.Reason,
            cancellations.GetValueOrDefault(row.InvoiceId)?.ActorUserId,
            cancellations.GetValueOrDefault(row.InvoiceId)?.VoidedAtUtc,
            cancellations.GetValueOrDefault(row.InvoiceId)?.ReplacementInvoiceId)).ToList();
    }

    public async Task<IReadOnlyList<LeaseBalanceReadModel>> GetLeaseBalancesAsync(
        Guid organizationId,
        CancellationToken cancellationToken)
    {
        var invoices = await GetInvoicesAsync(organizationId, cancellationToken);
        var leases = await dbContext.Leases.AsNoTracking()
            .Where(lease => lease.OrganizationId == organizationId)
            .Select(lease => new { lease.Id, Currency = lease.MonthlyRent.Currency })
            .ToListAsync(cancellationToken);
        var tenantRows = await (
            from association in dbContext.LeaseTenants.AsNoTracking()
            join tenant in dbContext.Tenants.AsNoTracking()
                on new { association.OrganizationId, association.TenantId }
                equals new { tenant.OrganizationId, TenantId = tenant.Id }
            where association.OrganizationId == organizationId
                && tenant.OrganizationId == organizationId
                && association.EndDate == null
            select new
            {
                association.LeaseId,
                association.TenantId,
                tenant.DisplayName,
                association.StartDate,
                association.IsPrimaryBillingContact
            }).ToListAsync(cancellationToken);

        var invoicesByLease = invoices.GroupBy(x => x.LeaseId)
            .ToDictionary(group => group.Key, group => group.ToArray());
        var tenantsByLease = tenantRows.GroupBy(x => x.LeaseId)
            .ToDictionary(group => group.Key, group => group
                .OrderByDescending(x => x.IsPrimaryBillingContact)
                .ThenBy(x => x.DisplayName)
                .ThenBy(x => x.TenantId)
                .ToArray());

        return leases.OrderBy(lease => lease.Id).Select(lease =>
        {
            var leaseInvoices = invoicesByLease.GetValueOrDefault(lease.Id) ?? [];
            var balances = leaseInvoices
                .GroupBy(invoice => invoice.Currency)
                .OrderBy(group => group.Key)
                .Select(group => new LeaseCurrencyBalanceReadModel(
                    group.Key, group.Sum(invoice => invoice.OutstandingBalance)))
                .ToArray();
            if (balances.Length == 0)
                balances = [new LeaseCurrencyBalanceReadModel(lease.Currency, 0m)];

            var associations = tenantsByLease.GetValueOrDefault(lease.Id) ?? [];
            var tenants = associations.Select(association =>
                new LeaseTenantAssociationReadModel(
                    association.TenantId, association.DisplayName, association.StartDate)).ToArray();
            var contact = associations.FirstOrDefault(association => association.IsPrimaryBillingContact);
            var billingContact = contact is null
                ? null
                : new LeaseBillingContactReadModel(contact.TenantId, contact.DisplayName);

            return new LeaseBalanceReadModel(lease.Id, balances, billingContact, tenants);
        }).ToArray();
    }
}
