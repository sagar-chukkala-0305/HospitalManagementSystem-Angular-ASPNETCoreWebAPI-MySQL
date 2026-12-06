using HospitalManagement.BLL.Interfaces;
using HospitalManagement.DTO.Auth;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HospitalManagement.API.Controllers;

[ApiController]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
[Route("api/[controller]")]
public class PortalsController : AdministrationControllerBase
{
    private readonly IPortalService _portalService;

    public PortalsController(IPortalService portalService)
    {
        _portalService = portalService;
    }

    [HttpGet]
    public async Task<IActionResult> GetPortals(
        [FromQuery] string? searchTerm,
        [FromQuery] bool forAdministration,
        CancellationToken cancellationToken)
    {
        var canViewAllPortals = HasPermission("portals", "view")
            || (forAdministration
                && (HasPermission("facilities", "view")
                    || HasPermission("userfacilities", "view")
                    || HasPermission("userroles", "view")));
        return canViewAllPortals
            ? Ok(await _portalService.GetPortalsAsync(searchTerm, cancellationToken))
            : Forbid();
    }

    [HttpGet("{id:long}")]
    public async Task<IActionResult> GetPortalById(long id, CancellationToken cancellationToken)
    {
        if (!HasPermission("portals", "view")) return Forbid();
        var portal = await _portalService.GetPortalByIdAsync(id, cancellationToken);
        return portal is null ? NotFound() : Ok(portal);
    }

    [HttpPost]
    public async Task<IActionResult> CreatePortal(
        [FromBody] CreatePortalRequestDTO request,
        CancellationToken cancellationToken)
    {
        if (!HasPermission("portals", "create")) return Forbid();
        var portal = await _portalService.CreatePortalAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetPortalById), new { id = portal.PortalId }, portal);
    }

    [HttpPut("{id:long}")]
    public async Task<IActionResult> UpdatePortal(
        long id,
        [FromBody] UpdatePortalRequestDTO request,
        CancellationToken cancellationToken)
    {
        if (!HasPermission("portals", "update")) return Forbid();
        var portal = await _portalService.UpdatePortalAsync(id, request, cancellationToken);
        return portal is null ? NotFound() : Ok(portal);
    }

    [HttpDelete("{id:long}")]
    public async Task<IActionResult> DeletePortal(long id, CancellationToken cancellationToken)
    {
        if (!HasPermission("portals", "delete")) return Forbid();
        if (!await _portalService.DeletePortalAsync(id, cancellationToken))
        {
            return NotFound();
        }

        return NoContent();
    }
}
