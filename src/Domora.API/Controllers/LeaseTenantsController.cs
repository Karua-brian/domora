using Domora.API.Common.Authorization;
using Domora.Application.Leasing;
using Microsoft.AspNetCore.Mvc;

namespace Domora.API.Controllers;

[ApiController]
[Route("api/leases/{leaseId:guid}/tenants")]
[RequireOrganizationAccess]
public sealed class LeaseTenantsController(LeaseTenantHandlers handlers) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<LeaseTenantResponse>>> Get(Guid leaseId, CancellationToken cancellationToken) =>
        Ok(await handlers.GetAsync(leaseId, cancellationToken));

    [HttpPost]
    public async Task<IActionResult> Add(Guid leaseId, AddLeaseTenantRequest request, CancellationToken cancellationToken)
    {
        await handlers.AddAsync(leaseId, request.TenantId, request.StartDate, cancellationToken);
        return NoContent();
    }

    [HttpPut("primary-billing-contact")]
    public async Task<IActionResult> SetPrimary(Guid leaseId, SetPrimaryBillingContactRequest request, CancellationToken cancellationToken)
    {
        await handlers.SetPrimaryAsync(leaseId, request.TenantId, cancellationToken);
        return NoContent();
    }

    [HttpPost("{tenantId:guid}/end")]
    public async Task<IActionResult> End(Guid leaseId, Guid tenantId, EndLeaseTenantRequest request, CancellationToken cancellationToken)
    {
        await handlers.EndAsync(leaseId, tenantId, request.EndDate, request.ReplacementPrimaryTenantId, cancellationToken);
        return NoContent();
    }
}

public sealed record AddLeaseTenantRequest(Guid TenantId, DateOnly StartDate);
public sealed record SetPrimaryBillingContactRequest(Guid TenantId);
public sealed record EndLeaseTenantRequest(DateOnly EndDate, Guid? ReplacementPrimaryTenantId);
