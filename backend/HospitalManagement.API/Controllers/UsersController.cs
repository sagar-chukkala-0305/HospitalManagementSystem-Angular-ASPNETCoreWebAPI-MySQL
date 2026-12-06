using HospitalManagement.BLL.Interfaces;
using HospitalManagement.DTO.Auth;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HospitalManagement.API.Controllers;

[ApiController]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
[Route("api/[controller]")]
public class UsersController : AdministrationControllerBase
{
    private readonly IUserService _userService;

    public UsersController(IUserService userService)
    {
        _userService = userService;
    }

    [HttpGet]
    public async Task<IActionResult> GetUsers(
        [FromQuery] string? searchTerm,
        [FromQuery] long? portalId,
        [FromQuery] bool includeInactive,
        CancellationToken cancellationToken)
    {
        if (portalId.HasValue
            ? !HasPortalPermission("users", "view", portalId.Value)
            : !HasPermission("users", "view"))
        {
            return Forbid();
        }

        return Ok(await _userService.GetUsersAsync(
            searchTerm, portalId, includeInactive, cancellationToken));
    }

    [HttpGet("{id:long}")]
    public async Task<IActionResult> GetUserById(long id, CancellationToken cancellationToken)
    {
        var user = await _userService.GetUserByIdAsync(id, cancellationToken);
        if (user is null) return NotFound();
        return CanManageUser(user, "view") ? Ok(user) : Forbid();
    }

    [HttpPost]
    public async Task<IActionResult> CreateUser(
        [FromBody] CreateUserRequestDTO request,
        CancellationToken cancellationToken)
    {
        if (request.PortalId is not int portalId
            || (portalId == 0
                ? !HasPermission("users", "create")
                : !HasPortalPermission("users", "create", portalId)))
        {
            return Forbid();
        }
        var user = await _userService.CreateUserAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetUserById), new { id = user.UserId }, user);
    }

    [HttpPut("{id:long}")]
    public async Task<IActionResult> UpdateUser(
        long id,
        [FromBody] UpdateUserRequestDTO request,
        CancellationToken cancellationToken)
    {
        var existingUser = await _userService.GetUserByIdAsync(id, cancellationToken);
        if (existingUser is null) return NotFound();
        if (!CanManageUser(existingUser, "update")) return Forbid();
        if (request.PortalId is not int requestedPortalId
            || requestedPortalId != (existingUser.PortalId ?? 0)
            || (requestedPortalId == 0
                ? !HasPermission("users", "update")
                : !HasPortalPermission("users", "update", requestedPortalId)))
        {
            return Forbid();
        }

        var actorId = CurrentUserId;
        var actorIsSuperAdmin = actorId.HasValue
            && await _userService.IsSuperAdminAsync(actorId.Value, cancellationToken);
        var targetHasProtectedRole = await _userService.HasProtectedAdminRoleAsync(id, cancellationToken);
        if (request.IsLocked != existingUser.IsLocked && !actorIsSuperAdmin)
        {
            return Forbid();
        }
        if (targetHasProtectedRole
            && (request.IsActive != existingUser.IsActive || request.IsLocked != existingUser.IsLocked)
            && !actorIsSuperAdmin)
        {
            return Forbid();
        }
        if (targetHasProtectedRole && (!request.IsActive || request.IsLocked))
        {
            return Conflict(new { message = "Admin and Super Admin accounts must remain active and unlocked." });
        }

        if (!await _userService.UpdateUserAsync(id, request, cancellationToken))
        {
            return NotFound();
        }

        var user = await _userService.GetUserByIdAsync(id, cancellationToken);
        if (user is null)
        {
            throw new InvalidOperationException("The updated user could not be loaded.");
        }

        return Ok(user);
    }

    [HttpDelete("{id:long}")]
    public async Task<IActionResult> DeleteUser(long id, CancellationToken cancellationToken)
    {
        var existingUser = await _userService.GetUserByIdAsync(id, cancellationToken);
        if (existingUser is null) return NotFound();
        if (!CanManageUser(existingUser, "delete")) return Forbid();
        if (await _userService.HasProtectedAdminRoleAsync(id, cancellationToken))
        {
            return Conflict(new { message = "Admin and Super Admin accounts cannot be deleted or locked." });
        }
        if (!await _userService.DeleteUserAsync(id, cancellationToken))
        {
            return NotFound();
        }

        return NoContent();
    }

    private bool CanManageUser(UserSummaryDTO user, string action)
        => user.PortalId is > 0
            ? HasPortalPermission("users", action, user.PortalId.Value)
            : HasPermission("users", action);
}