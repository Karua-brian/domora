using System.ComponentModel.DataAnnotations;

namespace Domora.API.Leases;

public sealed record RegisterLeaseRequest
{
    public Guid UnitId { get; init; }
    public Guid TenantId { get; init; }
    public Guid[]? TenantIds { get; init; }
    public Guid? PrimaryBillingContactId { get; init; }

    [Range(0.01, double.MaxValue)]
    public decimal MonthlyRent { get; init; }

    [Required]
    public string Currency { get; init; } = null!;
}
