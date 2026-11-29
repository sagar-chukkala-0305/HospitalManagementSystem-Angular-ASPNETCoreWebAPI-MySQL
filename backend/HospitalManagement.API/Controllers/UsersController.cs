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
        CancellationToken cancellationToken)
        => HasPermission("users", "view")
            ? Ok(await _userService.GetUsersAsync(searchTerm, cancellationToken))
            : Forbid();

    [HttpGet("{id:long}")]
    public async Task<IActionResult> GetUserById(long id, CancellationToken cancellationToken)
    {
        if (!HasPermission("users", "view")) return Forbid();
        var user = await _userService.GetUserByIdAsync(id, cancellationToken);
        return user is null ? NotFound() : Ok(user);
    }

    [HttpPost]
    public async Task<IActionResult> CreateUser(
        [FromBody] CreateUserRequestDTO request,
        CancellationToken cancellationToken)
    {
        if (!HasPermission("users", "create")) return Forbid();
        var user = await _userService.CreateUserAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetUserById), new { id = user.UserId }, user);
    }

    [HttpPut("{id:long}")]
    public async Task<IActionResult> UpdateUser(
        long id,
        [FromBody] UpdateUserRequestDTO request,
        CancellationToken cancellationToken)
    {
        if (!HasPermission("users", "update")) return Forbid();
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
        if (!HasPermission("users", "delete")) return Forbid();
        if (!await _userService.DeleteUserAsync(id, cancellationToken))
        {
            return NotFound();
        }

        return NoContent();
    }
}