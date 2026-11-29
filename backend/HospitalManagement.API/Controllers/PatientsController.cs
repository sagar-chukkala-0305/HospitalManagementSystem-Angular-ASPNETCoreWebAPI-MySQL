using HospitalManagement.BLL.Interfaces;
using HospitalManagement.DTO.Auth;
using HospitalManagement.DTO.Common;
using HospitalManagement.DTO.Patient;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HospitalManagement.API.Controllers;

[ApiController]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
[Route("api/[controller]")]
public class PatientsController : AdministrationControllerBase
{
    private readonly IPatientService _patientService;
    private readonly IUserService _userService;

    public PatientsController(IPatientService patientService, IUserService userService)
    {
        _patientService = patientService;
        _userService = userService;
    }

    [HttpPost]
    public async Task<IActionResult> CreatePatient(
        [FromBody] PatientDTO patient,
        CancellationToken cancellationToken)
    {
        if (!HasPermission("patients", "create", patient.PortalId)
            || !await HasFacilityAccessAsync(patient.PortalId, patient.FacilityId, cancellationToken))
            return Forbid();
        var result = await _patientService.CreatePatientAsync(patient, cancellationToken);
        if (!result.Success)
        {
            return BadRequest(result);
        }
        return Ok(result);
    }

    [HttpGet("{id}")]
    public async Task<IActionResult> GetPatient(
        long id,
        [FromQuery] long portalId,
        [FromQuery] long facilityId,
        CancellationToken cancellationToken)
    {
        if (!HasPermission("patients", "view", portalId)
            || !await HasFacilityAccessAsync(portalId, facilityId, cancellationToken))
            return Forbid();
        var result = await _patientService.GetPatientByIdAsync(id, portalId, facilityId, cancellationToken);
        if (!result.Success)
        {
            return NotFound(result);
        }
        return Ok(result);
    }

    [HttpPut("{id}")]
    public async Task<IActionResult> UpdatePatient(
        long id,
        [FromBody] PatientDTO patient,
        CancellationToken cancellationToken)
    {
        if (!HasPermission("patients", "update", patient.PortalId)
            || !await HasFacilityAccessAsync(patient.PortalId, patient.FacilityId, cancellationToken))
            return Forbid();
        if (id != patient.PatientId)
        {
            return BadRequest(new { success = false, message = "Patient ID mismatch" });
        }
        var result = await _patientService.UpdatePatientAsync(patient, cancellationToken);
        if (!result.Success)
        {
            return BadRequest(result);
        }
        return Ok(result);
    }

    [HttpDelete("{id}")]
    public async Task<IActionResult> DeletePatient(
        long id,
        [FromQuery] long portalId,
        [FromQuery] long facilityId,
        CancellationToken cancellationToken)
    {
        if (!HasPermission("patients", "delete", portalId)
            || !await HasFacilityAccessAsync(portalId, facilityId, cancellationToken))
            return Forbid();
        var result = await _patientService.DeletePatientAsync(id, portalId, facilityId, cancellationToken);
        if (!result.Success)
        {
            return BadRequest(result);
        }
        return Ok(result);
    }

    [HttpPost("list")]
    public async Task<IActionResult> GetPatients(
        [FromBody] PatientListRequestDTO request,
        CancellationToken cancellationToken)
    {
        if (!HasPermission("patients", "view", request.PortalId)
            || !await HasFacilityAccessAsync(request.PortalId, request.FacilityId, cancellationToken))
            return Forbid();
        var result = await _patientService.GetPatientsAsync(request, cancellationToken);
        return Ok(result);
    }

    private async Task<bool> HasFacilityAccessAsync(
        long portalId,
        long facilityId,
        CancellationToken cancellationToken)
    {
        if (!HasPortalAccess(portalId)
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