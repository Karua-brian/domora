namespace Domora.Application.Common.Authorization;

/// <summary>Evaluates capabilities for the current user and organization membership.</summary>
public interface IOrganizationAuthorization
{
    Task EnsureCanAsync(FinancialCapability capability, CancellationToken cancellationToken = default);
}

