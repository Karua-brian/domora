namespace Domora.Application.Tenants;

public sealed record TenantResponse(
    Guid Id, 
    string DisplayName, 
    string? Email, 
    string? PhoneNumber, 
    DateTime CreatedAtUtc, 
    DateTime? ArchivedAtUtc
);
