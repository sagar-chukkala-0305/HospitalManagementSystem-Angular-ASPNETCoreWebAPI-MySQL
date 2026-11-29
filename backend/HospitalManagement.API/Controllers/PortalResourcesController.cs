using HospitalManagement.BLL.Interfaces;
using HospitalManagement.DTO.Auth;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HospitalManagement.API.Controllers;

[ApiController]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
[Route("api/portal-data/{resource}")]
public sealed class PortalResourcesController : AdministrationControllerBase
{
    private readonly IPortalResourceService _service;

    public PortalResourcesController(IPortalResourceService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<IActionResult> GetAll(
        string resource,
        [FromQuery] long portalId,
        [FromQuery] string? searchTerm,
        CancellationToken cancellationToken)
    {
        if (IsFacilityScopedResource(resource)) return NotFound();
        if (!HasPermission(resource, "view", portalId) || !HasPortalAccess(portalId))
            return Forbid();
        return Ok(await _service.GetAllAsync(resource, portalId, searchTerm, cancellationToken));
    }

    [HttpGet("{id:long}")]
    public async Task<IActionResult> GetById(
        string resource,
        long id,
        [FromQuery] long portalId,
        CancellationToken cancellationToken)
    {
        if (IsFacilityScopedResource(resource)) return NotFound();
        if (!HasPermission(resource, "view", portalId) || !HasPortalAccess(portalId))
            return Forbid();
        var record = await _service.GetByIdAsync(resource, portalId, id, cancellationToken);
        return record is null ? NotFound() : Ok(record);
    }

    [HttpPost]
    public async Task<IActionResult> Create(
        string resource,
        [FromQuery] long portalId,
        [FromBody] AdminRecordRequestDTO request,
        CancellationToken cancellationToken)
    {
        if (IsFacilityScopedResource(resource)) return NotFound();
        if (!HasPermission(resource, "create", portalId) || !HasPortalAccess(portalId))
            return Forbid();
        var record = await _service.CreateAsync(resource, portalId, request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { resource, id = record.Id, portalId }, record);
    }

    [HttpPut("{id:long}")]
    public async Task<IActionResult> Update(
        string resource,
        long id,
        [FromQuery] long portalId,
        [FromBody] AdminRecordRequestDTO request,
        CancellationToken cancellationToken)
    {
        if (IsFacilityScopedResource(resource)) return NotFound();
        if (!HasPermission(resource, "update", portalId) || !HasPortalAccess(portalId))
            return Forbid();
        var record = await _service.UpdateAsync(resource, portalId, id, request, cancellationToken);
        return record is null ? NotFound() : Ok(record);
    }

    [HttpDelete("{id:long}")]
    public async Task<IActionResult> Delete(
        string resource,
        long id,
        [FromQuery] long portalId,
        CancellationToken cancellationToken)
    {
        if (IsFacilityScopedResource(resource)) return NotFound();
        if (!HasPermission(resource, "delete", portalId) || !HasPortalAccess(portalId))
            return Forbid();
        return await _service.DeleteAsync(resource, portalId, id, cancellationToken) ? NoContent() : NotFound();
    }

    private static bool IsFacilityScopedResource(string resource)
        => string.Equals(resource, "appointments", StringComparison.OrdinalIgnoreCase)
            || string.Equals(resource, "providers", StringComparison.OrdinalIgnoreCase)
            || string.Equals(resource, "medications", StringComparison.OrdinalIgnoreCase)
            || string.Equals(resource, "encounters", StringComparison.OrdinalIgnoreCase)
            || string.Equals(resource, "labs", StringComparison.OrdinalIgnoreCase)
            || string.Equals(resource, "bills", StringComparison.OrdinalIgnoreCase);
}
