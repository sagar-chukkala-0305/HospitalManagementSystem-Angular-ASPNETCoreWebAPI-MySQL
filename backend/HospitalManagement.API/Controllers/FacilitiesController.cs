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
    private readonly IUserService _userService;

    public FacilitiesController(IFacilityService facilityService, IUserService userService)
    {
        _facilityService = facilityService;
        _userService = userService;
    }

    [HttpGet]
    public async Task<IActionResult> GetFacilities(
        [FromQuery] long? userId,
        [FromQuery] long? portalId,
        [FromQuery] string? searchTerm,
        [FromQuery] bool forAdministration,
        [FromQuery] bool includeInactive,
        CancellationToken cancellationToken)
    {
        if (userId.HasValue && userId != CurrentUserId)
            return Forbid();

        if (forAdministration)
        {
            if (!portalId.HasValue
                || !HasPortalPermission("view", portalId.Value))
            {
                return Forbid();
            }

            return Ok(await _facilityService.GetFacilitiesAsync(
                userId: null,
                portalId,
                includeInactive,
                searchTerm,
                cancellationToken));
        }

        if (portalId.HasValue && !HasPortalAccess(portalId.Value))
            return Forbid();
        if (!portalId.HasValue && !HasPermission("facilities", "view"))
            return Forbid();

        var facilities = await _facilityService.GetFacilitiesAsync(
            portalId.HasValue && !IsPatientRole ? CurrentUserId : null,
            portalId,
            includeInactive: !portalId.HasValue,
            searchTerm: searchTerm,
            cancellationToken: cancellationToken);
        if (IsPatientRole && CurrentUserId is long patientUserId)
        {
            var mappings = await _userService.GetPatientAccountMappingsAsync(
                patientUserId, cancellationToken);
            facilities = facilities.Where(facility => mappings.Any(mapping =>
                mapping.PortalId == facility.PortalId
                && mapping.FacilityId == facility.FacilityId)).ToList();
        }

        return Ok(facilities);
    }

    [HttpGet("{id:long}")]
    public async Task<IActionResult> GetFacilityById(long id, CancellationToken cancellationToken)
    {
        var facility = await _facilityService.GetFacilityByIdAsync(id, cancellationToken);
        if (facility is null) return NotFound();
        return HasPortalPermission("view", facility.PortalId)
                ? Ok(facility)
                : Forbid();
    }

    [HttpPost]
    public async Task<IActionResult> CreateFacility(
        [FromBody] CreateFacilityRequestDTO request,
        CancellationToken cancellationToken)
    {
        if (!HasPortalPermission("create", request.PortalId))
            return Forbid();
        var facility = await _facilityService.CreateFacilityAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetFacilityById), new { id = facility.FacilityId }, facility);
    }

    [HttpPut("{id:long}")]
    public async Task<IActionResult> UpdateFacility(
        long id,
        [FromBody] UpdateFacilityRequestDTO request,
        CancellationToken cancellationToken)
    {
        var existingFacility = await _facilityService.GetFacilityByIdAsync(id, cancellationToken);
        if (existingFacility is null) return NotFound();
        if (existingFacility.PortalId != request.PortalId)
        {
            return Conflict(new { message = "A facility cannot be moved to another portal." });
        }
        if (!HasPortalPermission("update", existingFacility.PortalId))
            return Forbid();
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
        var facility = await _facilityService.GetFacilityByIdAsync(id, cancellationToken);
        if (facility is null) return NotFound();
        if (!HasPortalPermission("delete", facility.PortalId))
            return Forbid();
        if (!await _facilityService.DeleteFacilityAsync(id, cancellationToken))
        {
            return NotFound();
        }

        return NoContent();
    }

    private bool HasPortalPermission(string action, long portalId)
        => HasPermission("facilities", action, portalId)
            && (HasPortalAccess(portalId) || HasPermission("facilities", action));
}