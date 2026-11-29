using HospitalManagement.BLL.Interfaces;
using HospitalManagement.DTO.Auth;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HospitalManagement.API.Controllers;

[ApiController]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
[Route("api/admin/resources")]
public sealed class AdminResourcesController : AdministrationControllerBase
{
    private static readonly HashSet<string> ReadOnlyResources =
        new(StringComparer.OrdinalIgnoreCase)
        {
            "sessions",
            "userlogintracking",
            "authentication"
        };

    private readonly IAdminResourceService _service;

    public AdminResourcesController(IAdminResourceService service)
    {
        _service = service;
    }

    [HttpGet("{resource}")]
    public async Task<IActionResult> GetAll(
        string resource,
        [FromQuery] string? searchTerm,
        CancellationToken cancellationToken)
    {
        if (!HasPermission(resource, "view")) return Forbid();
        return Ok(await _service.GetAllAsync(resource, searchTerm, cancellationToken));
    }

    [HttpGet("{resource}/{id:long}")]
    public async Task<IActionResult> GetById(
        string resource,
        long id,
        CancellationToken cancellationToken)
    {
        if (!HasPermission(resource, "view")) return Forbid();
        var record = await _service.GetByIdAsync(resource, id, cancellationToken);
        return record is null ? NotFound() : Ok(record);
    }

    [HttpPost("{resource}")]
    public async Task<IActionResult> Create(
        string resource,
        [FromBody] AdminRecordRequestDTO request,
        CancellationToken cancellationToken)
    {
        if (!HasPermission(resource, "create")) return Forbid();
        if (ReadOnlyResources.Contains(resource)) return StatusCode(StatusCodes.Status405MethodNotAllowed);
        var record = await _service.CreateAsync(resource, request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { resource, id = record.Id }, record);
    }

    [HttpPut("{resource}/{id:long}")]
    public async Task<IActionResult> Update(
        string resource,
        long id,
        [FromBody] AdminRecordRequestDTO request,
        CancellationToken cancellationToken)
    {
        if (!HasPermission(resource, "update")) return Forbid();
        if (ReadOnlyResources.Contains(resource)) return StatusCode(StatusCodes.Status405MethodNotAllowed);
        var record = await _service.UpdateAsync(resource, id, request, cancellationToken);
        return record is null ? NotFound() : Ok(record);
    }

    [HttpDelete("{resource}/{id:long}")]
    public async Task<IActionResult> Delete(
        string resource,
        long id,
        CancellationToken cancellationToken)
    {
        if (!HasPermission(resource, "delete")) return Forbid();
        if (ReadOnlyResources.Contains(resource)) return StatusCode(StatusCodes.Status405MethodNotAllowed);
        return await _service.DeleteAsync(resource, id, cancellationToken) ? NoContent() : NotFound();
    }

    [HttpPost("sessions/{sessionId:long}/revoke")]
    public async Task<IActionResult> RevokeSession(long sessionId, CancellationToken cancellationToken)
    {
        if (!HasPermission("sessions", "update")) return Forbid();
        return await _service.RevokeSessionAsync(sessionId, cancellationToken) ? NoContent() : NotFound();
    }
}
