using Domora.Domain.Common;

namespace Domora.Application.Leasing.Commands.RegisterLease;

public sealed record RegisterLeaseCommand
(
    Guid UnitId, 
    IReadOnlyList<Guid> TenantIds,
    Guid PrimaryBillingContactId,
    Money MonthlyRent,
    bool IsLegacySingleTenantRequest = false
    )
{
    public RegisterLeaseCommand(Guid unitId, Guid tenantId, Money monthlyRent)
        : this(unitId, [tenantId], tenantId, monthlyRent, true) { }
}
