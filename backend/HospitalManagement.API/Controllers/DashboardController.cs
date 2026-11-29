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

    public DashboardController(IClinicalService clinicalService)
    {
        _clinicalService = clinicalService;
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

        return Ok(await _clinicalService.GetDashboardAsync(portalId, facilityId, cancellationToken));
    }
}