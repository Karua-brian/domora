using System.ComponentModel.DataAnnotations;
using Domora.API.Common.Authorization;
using Domora.Application.Tenants;
using Microsoft.AspNetCore.Mvc;

namespace Domora.API.Controllers;

[ApiController]
[Route("api/tenants")]
[RequireOrganizationAccess]
public sealed class TenantsController(CreateTenantHandler create, ListTenantsHandler list) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType(typeof(TenantResponse), StatusCodes.Status201Created)]
    public async Task<IActionResult> Create(CreateTenantRequest request, CancellationToken cancellationToken)
    {
        var response = await create.Handle(request.DisplayName, request.Email, request.PhoneNumber, cancellationToken);
        return Created($"/api/tenants/{response.Id}", response);
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<TenantResponse>>> List(CancellationToken cancellationToken) =>
        Ok(await list.Handle(cancellationToken));
}

public sealed record CreateTenantRequest([Required, StringLength(200, MinimumLength = 1)] string DisplayName, [EmailAddress, StringLength(320)] string? Email, [StringLength(40)] string? PhoneNumber);
