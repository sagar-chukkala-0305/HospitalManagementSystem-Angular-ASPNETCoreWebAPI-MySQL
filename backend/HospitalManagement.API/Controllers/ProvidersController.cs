using HospitalManagement.BLL.Interfaces;
using HospitalManagement.DTO.Auth;
using HospitalManagement.DTO.Provider;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HospitalManagement.API.Controllers;

[ApiController]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
[Route("api/[controller]")]
public class ProvidersController : AdministrationControllerBase
{
    private readonly IProviderService _providerService;
    private readonly IUserService _userService;

    public ProvidersController(IProviderService providerService, IUserService userService)
    {
        _providerService = providerService;
        _userService = userService;
    }

    [HttpGet]
    public async Task<IActionResult> GetActiveProviders(
        [FromQuery] long portalId,
        [FromQuery] long facilityId,
        CancellationToken cancellationToken)
    {
        if (!await HasAccessAsync(portalId, facilityId, "view", cancellationToken))
        {
            return Forbid();
        }

        return Ok(await _providerService.GetActiveProvidersAsync(
            portalId, facilityId, cancellationToken));
    }

    [HttpPost("list")]
    public async Task<IActionResult> GetProviders(
        [FromBody] ProviderListRequestDTO request,
        CancellationToken cancellationToken)
    {
        if (!await HasAccessAsync(
            request.PortalId, request.FacilityId, "view", cancellationToken))
        {
            return Forbid();
        }

        var result = await _providerService.GetProvidersAsync(request, cancellationToken);
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpGet("{id:long}")]
    public async Task<IActionResult> GetProviderById(
        long id,
        [FromQuery] long portalId,
        [FromQuery] long facilityId,
        CancellationToken cancellationToken)
    {
        if (!await HasAccessAsync(portalId, facilityId, "view", cancellationToken))
        {
            return Forbid();
        }

        var result = await _providerService.GetProviderByIdAsync(
            id, portalId, facilityId, cancellationToken);
        return result.Success ? Ok(result) : NotFound(result);
    }

    [HttpPost]
    public async Task<IActionResult> CreateProvider(
        [FromBody] ProviderWriteRequestDTO request,
        CancellationToken cancellationToken)
    {
        if (!await HasAccessAsync(
            request.PortalId, request.FacilityId, "create", cancellationToken))
        {
            return Forbid();
        }

        var result = await _providerService.CreateProviderAsync(request, cancellationToken);
        if (!result.Success || result.Data is null)
        {
            return BadRequest(result);
        }

        return CreatedAtAction(
            nameof(GetProviderById),
            new
            {
                id = result.Data.ProviderId,
                portalId = request.PortalId,
                facilityId = request.FacilityId
            },
            result);
    }

    [HttpPut("{id:long}")]
    public async Task<IActionResult> UpdateProvider(
        long id,
        [FromBody] ProviderWriteRequestDTO request,
        CancellationToken cancellationToken)
    {
        if (!await HasAccessAsync(
            request.PortalId, request.FacilityId, "update", cancellationToken))
        {
            return Forbid();
        }

        var result = await _providerService.UpdateProviderAsync(id, request, cancellationToken);
        return result.Success ? Ok(result) : BadRequest(result);
    }

    [HttpDelete("{id:long}")]
    public async Task<IActionResult> DeactivateProvider(
        long id,
        [FromQuery] long portalId,
        [FromQuery] long facilityId,
        CancellationToken cancellationToken)
    {
        if (!await HasAccessAsync(portalId, facilityId, "delete", cancellationToken))
        {
            return Forbid();
        }

        var result = await _providerService.DeactivateProviderAsync(
            id, portalId, facilityId, cancellationToken);
        return result.Success ? Ok(result) : NotFound(result);
    }

    private async Task<bool> HasAccessAsync(
        long portalId,
        long facilityId,
        string action,
        CancellationToken cancellationToken)
    {
        if (!HasPermission("providers", action, portalId)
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
