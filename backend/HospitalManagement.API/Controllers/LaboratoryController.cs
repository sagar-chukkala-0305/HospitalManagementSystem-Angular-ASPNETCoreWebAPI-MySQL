using HospitalManagement.BLL.Interfaces;
using HospitalManagement.DTO.Auth;
using HospitalManagement.DTO.Common;
using HospitalManagement.DTO.Laboratory;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HospitalManagement.API.Controllers;

[ApiController]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
[Route("api/[controller]")]
public sealed class LaboratoryController : AdministrationControllerBase
{
    private readonly ILaboratoryService _laboratoryService;
    private readonly IUserService _userService;

    public LaboratoryController(
        ILaboratoryService laboratoryService,
        IUserService userService)
    {
        _laboratoryService = laboratoryService;
        _userService = userService;
    }

    /// <summary>Searches laboratory records in the selected facility.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<LaboratoryListResponseDTO>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetLaboratories(
        [FromQuery] long portalId,
        [FromQuery] long facilityId,
        [FromQuery] int pageNumber,
        [FromQuery] int pageSize,
        [FromQuery] string? searchTerm,
        CancellationToken cancellationToken)
    {
        if (!await HasAccessAsync(portalId, facilityId, "view", cancellationToken))
        {
            return Forbid();
        }

        var result = await _laboratoryService.GetLaboratoriesAsync(
            new LaboratoryListRequestDTO(portalId, facilityId, pageNumber, pageSize, searchTerm),
            cancellationToken);
        return result.Success ? Ok(result) : BadRequest(result);
    }

    /// <summary>Returns patient, provider, and appointment choices for the selected facility.</summary>
    [HttpGet("options")]
    [ProducesResponseType(typeof(ApiResponse<LaboratoryOptionsDTO>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetOptions(
        [FromQuery] long portalId,
        [FromQuery] long facilityId,
        CancellationToken cancellationToken)
    {
        if (!await HasAccessAsync(portalId, facilityId, "view", cancellationToken))
        {
            return Forbid();
        }

        var result = await _laboratoryService.GetOptionsAsync(
            portalId, facilityId, cancellationToken);
        return result.Success ? Ok(result) : BadRequest(result);
    }

    /// <summary>Returns one laboratory order from the selected facility.</summary>
    [HttpGet("{id:long}")]
    [ProducesResponseType(typeof(ApiResponse<LaboratoryDTO>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetById(
        long id,
        [FromQuery] long portalId,
        [FromQuery] long facilityId,
        CancellationToken cancellationToken)
    {
        if (!await HasAccessAsync(portalId, facilityId, "view", cancellationToken))
        {
            return Forbid();
        }

        var result = await _laboratoryService.GetLaboratoryByIdAsync(
            id, portalId, facilityId, cancellationToken);
        return result.Success ? Ok(result) : NotFound(result);
    }

    /// <summary>Creates a laboratory order for a patient and provider in the selected facility.</summary>
    [HttpPost]
    [ProducesResponseType(typeof(ApiResponse<LaboratoryDTO>), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Create(
        [FromBody] LaboratoryWriteRequestDTO request,
        CancellationToken cancellationToken)
    {
        if (!await HasAccessAsync(
            request.PortalId, request.FacilityId, "create", cancellationToken))
        {
            return Forbid();
        }

        var result = await _laboratoryService.CreateLaboratoryAsync(request, cancellationToken);
        if (!result.Success || result.Data is null)
        {
            return BadRequest(result);
        }

        return CreatedAtAction(
            nameof(GetById),
            new
            {
                id = result.Data.LabId,
                portalId = request.PortalId,
                facilityId = request.FacilityId
            },
            result);
    }

    /// <summary>Updates a non-cancelled laboratory order.</summary>
    [HttpPut("{id:long}")]
    [ProducesResponseType(typeof(ApiResponse<LaboratoryDTO>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Update(
        long id,
        [FromBody] LaboratoryWriteRequestDTO request,
        CancellationToken cancellationToken)
    {
        if (!await HasAccessAsync(
            request.PortalId, request.FacilityId, "update", cancellationToken))
        {
            return Forbid();
        }

        var result = await _laboratoryService.UpdateLaboratoryAsync(
            id, request, cancellationToken);
        return result.Success ? Ok(result) : BadRequest(result);
    }

    /// <summary>Cancels a laboratory order while retaining its clinical history.</summary>
    [HttpDelete("{id:long}")]
    [ProducesResponseType(typeof(ApiResponse<LaboratoryDTO>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Cancel(
        long id,
        [FromQuery] long portalId,
        [FromQuery] long facilityId,
        CancellationToken cancellationToken)
    {
        if (!await HasAccessAsync(portalId, facilityId, "delete", cancellationToken))
        {
            return Forbid();
        }

        var result = await _laboratoryService.CancelLaboratoryAsync(
            id, portalId, facilityId, cancellationToken);
        return result.Success ? Ok(result) : NotFound(result);
    }

    private async Task<bool> HasAccessAsync(
        long portalId,
        long facilityId,
        string action,
        CancellationToken cancellationToken)
    {
        if (!HasPermission("labs", action, portalId)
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
