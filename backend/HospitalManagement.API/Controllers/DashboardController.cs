using HospitalManagement.BLL.Interfaces;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HospitalManagement.API.Controllers;

[ApiController]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
[Route("api/[controller]")]
public class DashboardController : AdministrationControllerBase
{
    private readonly IClinicalService _clinicalService;
    private readonly IUserService _userService;

    public DashboardController(IClinicalService clinicalService, IUserService userService)
    {
        _clinicalService = clinicalService;
        _userService = userService;
    }

    [HttpGet]
    public async Task<IActionResult> GetDashboard(
        [FromQuery] long portalId,
        [FromQuery] long? facilityId,
        CancellationToken cancellationToken)
    {
        if (!HasPermission("dashboard", "view", portalId)
            || !HasPortalAccess(portalId)
            || (facilityId.HasValue && !HasFacilityAccess(facilityId.Value)))
            return Forbid();

        if (IsPatientRole)
        {
            var mapping = GetPatientAccount(portalId);
            if (!mapping.HasValue
                || facilityId != mapping.Value.FacilityId
                || CurrentUserId is not long userId
                || !(await _userService.GetPatientAccountMappingsAsync(userId, cancellationToken))
                    .Any(account => account.PortalId == portalId
                        && account.FacilityId == facilityId
                        && account.PatientId == mapping.Value.PatientId))
                return Forbid();

            return Ok(new
            {
                TotalPatients = 1,
                TotalProviders = (int?)null,
                TotalAppointments = (int?)null,
                TodaysAppointments = (int?)null,
                TotalEncounters = (int?)null,
                PendingLabs = (int?)null,
                OutstandingBalance = (decimal?)null
            });
        }

        var stats = await _clinicalService.GetDashboardAsync(portalId, facilityId, cancellationToken);
        if (!HasPermission("patients", "view", portalId)) stats.TotalPatients = null;
        if (!HasPermission("providers", "view", portalId)) stats.TotalProviders = null;
        if (!HasPermission("appointments", "view", portalId))
        {
            stats.TotalAppointments = null;
            stats.TodaysAppointments = null;
        }
        if (!HasPermission("encounters", "view", portalId)) stats.TotalEncounters = null;
        if (!HasPermission("labs", "view", portalId)) stats.PendingLabs = null;
        if (!HasPermission("bills", "view", portalId)) stats.OutstandingBalance = null;

        return Ok(stats);
    }
}