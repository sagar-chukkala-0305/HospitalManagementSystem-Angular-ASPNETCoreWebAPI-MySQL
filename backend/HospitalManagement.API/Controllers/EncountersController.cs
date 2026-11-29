using HospitalManagement.BLL.Interfaces;
using HospitalManagement.DTO.Auth;
using HospitalManagement.DTO.Encounter;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HospitalManagement.API.Controllers;

[ApiController]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
[Route("api/[controller]")]
public sealed class EncountersController : AdministrationControllerBase
{
    private readonly IEncounterService _encounterService;
    private readonly IUserService _userService;

    public EncountersController(
        IEncounterService encounterService,
        IUserService userService)
    {
        _encounterService = encounterService;
        _userService = userService;
    }

    [HttpGet]
    public async Task<IActionResult> GetEncounters(
        [FromQuery] long portalId,
        [FromQuery] long facilityId,
        [FromQuery] int pageNumber,
        [FromQuery] int pageSize,
        [FromQuery] string? searchTerm,
        [FromQuery] long? patientId,
        CancellationToken cancellationToken)
    {
        if (!await HasAccessAsync(
            portalId, facilityId, "view", cancellationToken))
        {
            return Forbid();
        }

        var request = new EncounterListRequestDTO
        {
            PortalId = portalId,
            FacilityId = facilityId,
            PageNumber = pageNumber,
            PageSize = pageSize,
            SearchTerm = searchTerm,
            PatientId = patientId
        };
        var result = await _encounterService.GetEncountersAsync(request, cancellationToken);
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpGet("{id:long}")]
    public async Task<IActionResult> GetEncounterById(
        long id,
        [FromQuery] long portalId,
        [FromQuery] long facilityId,
        CancellationToken cancellationToken)
    {
        if (!await HasAccessAsync(portalId, facilityId, "view", cancellationToken))
        {
            return Forbid();
        }

        var result = await _encounterService.GetEncounterByIdAsync(
            id, portalId, facilityId, cancellationToken);
        return result.Success ? Ok(result) : NotFound(result);
    }

    [HttpPost]
    public async Task<IActionResult> CreateEncounter(
        [FromBody] EncounterWriteRequestDTO request,
        CancellationToken cancellationToken)
    {
        if (!await HasAccessAsync(
            request.PortalId, request.FacilityId, "create", cancellationToken))
        {
            return Forbid();
        }

        var result = await _encounterService.CreateEncounterAsync(request, cancellationToken);
        if (!result.Success || result.Data is null)
        {
            return BadRequest(result);
        }

        return CreatedAtAction(
            nameof(GetEncounterById),
            new
            {
                id = result.Data.EncounterId,
                portalId = request.PortalId,
                facilityId = request.FacilityId
            },
            result);
    }

    [HttpPut("{id:long}")]
    public async Task<IActionResult> UpdateEncounter(
        long id,
        [FromBody] EncounterWriteRequestDTO request,
        CancellationToken cancellationToken)
    {
        if (!await HasAccessAsync(
            request.PortalId, request.FacilityId, "update", cancellationToken))
        {
            return Forbid();
        }

        var result = await _encounterService.UpdateEncounterAsync(
            id, request, cancellationToken);
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpDelete("{id:long}")]
    public async Task<IActionResult> VoidEncounter(
        long id,
        [FromQuery] long portalId,
        [FromQuery] long facilityId,
        CancellationToken cancellationToken)
    {
        if (!await HasAccessAsync(portalId, facilityId, "delete", cancellationToken))
        {
            return Forbid();
        }

        var result = await _encounterService.VoidEncounterAsync(
            id, portalId, facilityId, cancellationToken);
        return result.Success ? Ok(result) : NotFound(result);
    }

    private async Task<bool> HasAccessAsync(
        long portalId,
        long facilityId,
        string action,
        CancellationToken cancellationToken)
    {
        if (!HasPermission("encounters", action, portalId)
            || !HasPortalAccess(portalId)
            || !HasFacilityAccess(facilityId)
            || CurrentUserId is not long userId)
        {
            return false;
        }

        return await _userService.SelectFacilityAsync(
            userId,
            new SelectFacilityRequestDTO { PortalId = portalId, FacilityId = facilityId },
            cancellationToken);
    }
}
