using HospitalManagement.BLL.Interfaces;
using HospitalManagement.DTO.Auth;
using HospitalManagement.DTO.Workflow;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HospitalManagement.API.Controllers;

[ApiController]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
[Route("api/work-queues/{queue}")]
public sealed class WorkQueuesController : AdministrationControllerBase
{
    private readonly IWorkRequestService _workRequestService;
    private readonly IUserService _userService;

    public WorkQueuesController(
        IWorkRequestService workRequestService,
        IUserService userService)
    {
        _workRequestService = workRequestService;
        _userService = userService;
    }

    [HttpGet("options")]
    public async Task<IActionResult> GetOptions(
        string queue,
        [FromQuery] long portalId,
        [FromQuery] long facilityId,
        CancellationToken cancellationToken)
    {
        var permissionResource = GetPermissionResource(queue);
        if (permissionResource is null
            || !await HasFacilityPermissionAsync(
                permissionResource, "create", portalId, facilityId, cancellationToken))
        {
            return Forbid();
        }

        return Ok(await _workRequestService.GetOptionsAsync(portalId, cancellationToken));
    }

    [HttpGet]
    public async Task<IActionResult> GetAll(
        string queue,
        [FromQuery] long portalId,
        [FromQuery] long facilityId,
        [FromQuery] string? searchTerm,
        CancellationToken cancellationToken)
    {
        var permissionResource = GetPermissionResource(queue);
        if (permissionResource is null
            || !await HasFacilityPermissionAsync(
                permissionResource, "view", portalId, facilityId, cancellationToken))
        {
            return Forbid();
        }

        return Ok(await _workRequestService.GetAllAsync(
            queue, portalId, facilityId, searchTerm, cancellationToken));
    }

    [HttpPost]
    public async Task<IActionResult> Create(
        string queue,
        [FromBody] CreateWorkRequestDTO request,
        CancellationToken cancellationToken)
    {
        var permissionResource = GetPermissionResource(queue);
        if (permissionResource is null
            || !await HasFacilityPermissionAsync(
                permissionResource, "create", request.PortalId, request.FacilityId, cancellationToken)
            || CurrentUserId is not long userId)
        {
            return Forbid();
        }

        var created = await _workRequestService.CreateAsync(
            queue, request, userId, cancellationToken);
        return Created($"/api/work-queues/{queue}?portalId={request.PortalId}&facilityId={request.FacilityId}", created);
    }

    [HttpPut("{requestId:long}/status")]
    public async Task<IActionResult> UpdateStatus(
        string queue,
        long requestId,
        [FromQuery] long portalId,
        [FromQuery] long facilityId,
        [FromBody] UpdateWorkRequestStatusDTO request,
        CancellationToken cancellationToken)
    {
        var permissionResource = GetPermissionResource(queue);
        if (permissionResource is null
            || !await HasFacilityPermissionAsync(
                permissionResource, "update", portalId, facilityId, cancellationToken)
            || CurrentUserId is not long userId)
        {
            return Forbid();
        }

        var updated = await _workRequestService.UpdateStatusAsync(
            queue, requestId, portalId, facilityId, request.Status, userId, cancellationToken);
        return updated is null
            ? Conflict(new { message = "The request is missing or its status no longer allows this action." })
            : Ok(updated);
    }

    private async Task<bool> HasFacilityPermissionAsync(
        string resource,
        string action,
        long portalId,
        long facilityId,
        CancellationToken cancellationToken)
    {
        if (portalId <= 0
            || facilityId <= 0
            || CurrentUserId is not long userId
            || !HasPortalPermission(resource, action, portalId)
            || !HasPortalAccess(portalId)
            || !HasFacilityAccess(facilityId))
        {
            return false;
        }

        return await _userService.SelectFacilityAsync(
            userId,
            new SelectFacilityRequestDTO { PortalId = portalId, FacilityId = facilityId },
            cancellationToken);
    }

    private static string? GetPermissionResource(string queue)
        => queue.ToLowerInvariant() switch
        {
            "pharmacy" => "pharmacy",
            "laboratory" => "labqueue",
            _ => null
        };
}
