# Financial visibility MVP

Invoice balances are derived from invoice amounts less allocations belonging to active payments, plus reversals of those allocations. Voided invoices have zero outstanding balance. Arrears remain invoice-level records and begin the day after an invoice due date. An invoice due today is not overdue. The MVP resolves the organization's current date using `Africa/Nairobi` through `IOrganizationLocalDateProvider`, which isolates timezone selection for future organization-specific configuration.

## Lease balances and tenant balances

`GET /api/finances/lease-balances` is the lease-level financial view. It returns one record per lease, with outstanding totals grouped by currency, active tenant associations, and a separate nullable billing contact. A lease with no active tenant associations returns an empty `tenants` list and `billingContact: null`; it does not fall back to the legacy `Lease.TenantId` value. The same tenant may appear on multiple lease records, while each lease obligation is counted once.

Invoices on a lease can currently use different currencies, so the lease record contains a `balances` collection rather than adding unlike currencies together. A lease using one currency has one balance entry.

`GET /api/finances/tenant-balances` remains available with its existing response contract for compatibility. It groups invoice balances using each invoice row's `TenantId`, which currently resolves to the lease's primary billing contact. This endpoint is not an allocation of debt to that tenant and must not be used to represent individual co-tenant liability. New financial screens should use lease balances for receivables and show tenant associations and billing contact as separate metadata.
