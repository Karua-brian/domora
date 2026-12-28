using Domora.Domain.Common.Exceptions;

namespace Domora.Domain.Tenants;

public sealed class Tenant
{
    public Guid Id { get; private set; }
    public Guid OrganizationId { get; private set; }
    public string DisplayName { get; private set; } = null!;
    public string? Email { get; private set; }
    public string? PhoneNumber { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime? ArchivedAtUtc { get; private set; }

    private Tenant(
        Guid id, 
        Guid organizationId, 
        string displayName, 
        string? email, 
        string? phoneNumber, 
        DateTime createdAtUtc)
    {
        if (id == Guid.Empty || organizationId == Guid.Empty)
            throw new DomainValidationException("Tenant and organization IDs are required.");

        if (string.IsNullOrWhiteSpace(displayName))
            throw new DomainValidationException("Tenant display name is required.");

        Id = id;
        OrganizationId = organizationId;
        DisplayName = displayName.Trim();
        Email = string.IsNullOrWhiteSpace(email) ? null : email.Trim();
        PhoneNumber = string.IsNullOrWhiteSpace(phoneNumber) ? null : phoneNumber.Trim();
        CreatedAtUtc = DateTime.SpecifyKind(createdAtUtc, DateTimeKind.Utc);
    }
    private Tenant() { }

    public static Tenant Create(
        Guid organizationId, 
        string displayName, 
        string? email = null, 
        string? phoneNumber = null) => 
        new(
            Guid.NewGuid(), 
            organizationId, 
            displayName, 
            email, 
            phoneNumber, 
            DateTime.UtcNow);

    public static Tenant RestoreLegacy(
        Guid id, 
        Guid organizationId) =>
        new(
            id, 
            organizationId, 
            "Unverified legacy tenant", 
            null, null, DateTime.UtcNow);

    public void Archive(DateTime archivedAtUtc)
    {
        if (ArchivedAtUtc is not null) 
            throw new ResourceConflictException("Tenant is already archived.");

        ArchivedAtUtc = DateTime.SpecifyKind(archivedAtUtc, DateTimeKind.Utc);
    }
}