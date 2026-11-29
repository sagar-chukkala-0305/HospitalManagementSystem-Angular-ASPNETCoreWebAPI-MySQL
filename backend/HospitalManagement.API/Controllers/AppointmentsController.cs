using HospitalManagement.BLL.Interfaces;
using HospitalManagement.DTO.Appointment;
using HospitalManagement.DTO.Auth;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HospitalManagement.API.Controllers;

[ApiController]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
[Route("api/[controller]")]
public class AppointmentsController : AdministrationControllerBase
{
    private readonly IAppointmentService _appointmentService;
    private readonly IUserService _userService;

    public AppointmentsController(
        IAppointmentService appointmentService,
        IUserService userService)
    {
        _appointmentService = appointmentService;
        _userService = userService;
    }

    [HttpGet]
    public async Task<IActionResult> GetAppointments(
        [FromQuery] long portalId,
        [FromQuery] long facilityId,
        [FromQuery] int pageNumber,
        [FromQuery] int pageSize,
        [FromQuery] string? searchTerm,
        CancellationToken cancellationToken)
    {
        if (!HasPermission("appointments", "view", portalId)
            || !await HasFacilityAccessAsync(portalId, facilityId, cancellationToken))
        {
            return Forbid();
        }

        var result = await _appointmentService.GetAppointmentsAsync(new AppointmentListRequestDTO
        {
            PortalId = portalId,
            FacilityId = facilityId,
            PageNumber = pageNumber,
            PageSize = pageSize,
            SearchTerm = searchTerm ?? string.Empty
        }, cancellationToken);
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpGet("{id:long}")]
    public async Task<IActionResult> GetAppointmentById(
        long id,
        [FromQuery] long portalId,
        [FromQuery] long facilityId,
        CancellationToken cancellationToken)
    {
        if (!HasPermission("appointments", "view", portalId)
            || !await HasFacilityAccessAsync(portalId, facilityId, cancellationToken))
        {
            return Forbid();
        }

        var result = await _appointmentService.GetAppointmentByIdAsync(
            id, portalId, facilityId, cancellationToken);
        return result.Success ? Ok(result) : NotFound(result);
    }

    [HttpPost]
    public async Task<IActionResult> CreateAppointment(
        [FromBody] AppointmentWriteRequestDTO request,
        CancellationToken cancellationToken)
    {
        if (!HasPermission("appointments", "create", request.PortalId)
            || !await HasFacilityAccessAsync(request.PortalId, request.FacilityId, cancellationToken))
        {
            return Forbid();
        }

        var result = await _appointmentService.CreateAppointmentAsync(request, cancellationToken);
        if (!result.Success || result.Data is null)
        {
            return BadRequest(result);
        }

        return CreatedAtAction(
            nameof(GetAppointmentById),
            new
            {
                id = result.Data.AppointmentId,
                portalId = request.PortalId,
                facilityId = request.FacilityId
            },
            result);
    }

    [HttpPut("{id:long}")]
    public async Task<IActionResult> UpdateAppointment(
        long id,
        [FromBody] AppointmentWriteRequestDTO request,
        CancellationToken cancellationToken)
    {
        if (!HasPermission("appointments", "update", request.PortalId)
            || !await HasFacilityAccessAsync(request.PortalId, request.FacilityId, cancellationToken))
        {
            return Forbid();
        }

        var result = await _appointmentService.UpdateAppointmentAsync(id, request, cancellationToken);
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpDelete("{id:long}")]
    public async Task<IActionResult> CancelAppointment(
        long id,
        [FromQuery] long portalId,
        [FromQuery] long facilityId,
        CancellationToken cancellationToken)
    {
        if (!HasPermission("appointments", "delete", portalId)
            || !await HasFacilityAccessAsync(portalId, facilityId, cancellationToken))
        {
            return Forbid();
        }

        var result = await _appointmentService.CancelAppointmentAsync(
            id, portalId, facilityId, cancellationToken);
        return result.Success ? Ok(result) : NotFound(result);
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
