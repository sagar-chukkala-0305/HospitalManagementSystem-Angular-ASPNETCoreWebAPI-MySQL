using HospitalManagement.BLL.Interfaces;
using HospitalManagement.DTO.Auth;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HospitalManagement.API.Controllers;

[ApiController]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
[Route("api/[controller]")]
public class FacilitiesController : AdministrationControllerBase
{
    private readonly IFacilityService _facilityService;

    public FacilitiesController(IFacilityService facilityService)
    {
        _facilityService = facilityService;
    }

    [HttpGet]
    public async Task<IActionResult> GetFacilities(
        [FromQuery] long? userId,
        [FromQuery] long? portalId,
        [FromQuery] string? searchTerm,
        CancellationToken cancellationToken)
    {
        if (userId.HasValue && userId != CurrentUserId)
            return Forbid();
        if (portalId.HasValue && !HasPortalAccess(portalId.Value))
            return Forbid();
        if (!portalId.HasValue && !HasPermission("facilities", "view"))
            return Forbid();

        return Ok(await _facilityService.GetFacilitiesAsync(
            portalId.HasValue ? CurrentUserId : null,
            portalId,
            includeInactive: !portalId.HasValue,
            searchTerm: searchTerm,
            cancellationToken: cancellationToken));
    }

    [HttpGet("{id:long}")]
    public async Task<IActionResult> GetFacilityById(long id, CancellationToken cancellationToken)
    {
        if (!HasPermission("facilities", "view")) return Forbid();
        var facility = await _facilityService.GetFacilityByIdAsync(id, cancellationToken);
        return facility is null ? NotFound() : Ok(facility);
    }

    [HttpPost]
    public async Task<IActionResult> CreateFacility(
        [FromBody] CreateFacilityRequestDTO request,
        CancellationToken cancellationToken)
    {
        if (!HasPermission("facilities", "create")) return Forbid();
        var facility = await _facilityService.CreateFacilityAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetFacilityById), new { id = facility.FacilityId }, facility);
    }

    [HttpPut("{id:long}")]
    public async Task<IActionResult> UpdateFacility(
        long id,
        [FromBody] UpdateFacilityRequestDTO request,
        CancellationToken cancellationToken)
    {
        if (!HasPermission("facilities", "update")) return Forbid();
        if (!await _facilityService.UpdateFacilityAsync(id, request, cancellationToken))
        {
            return NotFound();
        }

        var facility = await _facilityService.GetFacilityByIdAsync(id, cancellationToken);
        if (facility is null)
        {
            throw new InvalidOperationException("The updated facility could not be loaded.");
        }

        return Ok(facility);
    }

    [HttpDelete("{id:long}")]
    public async Task<IActionResult> DeleteFacility(long id, CancellationToken cancellationToken)
    {
        if (!HasPermission("facilities", "delete")) return Forbid();
        if (!await _facilityService.DeleteFacilityAsync(id, cancellationToken))
        {
            return NotFound();
        }

        return NoContent();
    }
}