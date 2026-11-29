using HospitalManagement.BLL.Interfaces;
using HospitalManagement.DTO.Auth;
using HospitalManagement.DTO.Medication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HospitalManagement.API.Controllers;

[ApiController]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
[Route("api/[controller]")]
public class MedicationsController : AdministrationControllerBase
{
    private readonly IMedicationService _medicationService;
    private readonly IUserService _userService;

    public MedicationsController(
        IMedicationService medicationService,
        IUserService userService)
    {
        _medicationService = medicationService;
        _userService = userService;
    }

    [HttpGet]
    public async Task<IActionResult> GetMedications(
        [FromQuery] long portalId,
        [FromQuery] long facilityId,
        [FromQuery] long? patientId,
        CancellationToken cancellationToken)
    {
        if (!await HasAccessAsync(portalId, facilityId, "view", cancellationToken))
        {
            return Forbid();
        }

        return Ok(await _medicationService.GetMedicationsAsync(
            portalId, facilityId, patientId, cancellationToken));
    }

    [HttpPost("list")]
    public async Task<IActionResult> GetMedicationList(
        [FromBody] MedicationListRequestDTO request,
        CancellationToken cancellationToken)
    {
        if (!await HasAccessAsync(
            request.PortalId, request.FacilityId, "view", cancellationToken))
        {
            return Forbid();
        }

        var result = await _medicationService.GetMedicationListAsync(request, cancellationToken);
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpGet("{id:long}")]
    public async Task<IActionResult> GetMedicationById(
        long id,
        [FromQuery] long portalId,
        [FromQuery] long facilityId,
        CancellationToken cancellationToken)
    {
        if (!await HasAccessAsync(portalId, facilityId, "view", cancellationToken))
        {
            return Forbid();
        }

        var result = await _medicationService.GetMedicationByIdAsync(
            id, portalId, facilityId, cancellationToken);
        return result.Success ? Ok(result) : NotFound(result);
    }

    [HttpPost]
    public async Task<IActionResult> CreateMedication(
        [FromBody] MedicationWriteRequestDTO request,
        CancellationToken cancellationToken)
    {
        if (!await HasAccessAsync(
            request.PortalId, request.FacilityId, "create", cancellationToken))
        {
            return Forbid();
        }

        var result = await _medicationService.CreateMedicationAsync(request, cancellationToken);
        if (!result.Success || result.Data is null)
        {
            return BadRequest(result);
        }

        return CreatedAtAction(
            nameof(GetMedicationById),
            new
            {
                id = result.Data.MedicationId,
                portalId = request.PortalId,
                facilityId = request.FacilityId
            },
            result);
    }

    [HttpPut("{id:long}")]
    public async Task<IActionResult> UpdateMedication(
        long id,
        [FromBody] MedicationWriteRequestDTO request,
        CancellationToken cancellationToken)
    {
        if (!await HasAccessAsync(
            request.PortalId, request.FacilityId, "update", cancellationToken))
        {
            return Forbid();
        }

        var result = await _medicationService.UpdateMedicationAsync(id, request, cancellationToken);
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpDelete("{id:long}")]
    public async Task<IActionResult> DiscontinueMedication(
        long id,
        [FromQuery] long portalId,
        [FromQuery] long facilityId,
        CancellationToken cancellationToken)
    {
        if (!await HasAccessAsync(portalId, facilityId, "delete", cancellationToken))
        {
            return Forbid();
        }

        var result = await _medicationService.DiscontinueMedicationAsync(
            id, portalId, facilityId, cancellationToken);
        return result.Success ? Ok(result) : NotFound(result);
    }

    private async Task<bool> HasAccessAsync(
        long portalId,
        long facilityId,
        string action,
        CancellationToken cancellationToken)
    {
        if (!HasPermission("medications", action, portalId)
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
