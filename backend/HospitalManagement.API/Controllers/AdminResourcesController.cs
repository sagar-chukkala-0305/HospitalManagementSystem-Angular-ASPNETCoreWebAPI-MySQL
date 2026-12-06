using HospitalManagement.BLL.Interfaces;
using HospitalManagement.DTO.Auth;
using System.Text.Json;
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
            "authentication",
            "tabs"
        };

    private readonly IAdminResourceService _service;
    private readonly IFacilityService _facilityService;
    private readonly IUserService _userService;
    private readonly IPatientService _patientService;

    public AdminResourcesController(
        IAdminResourceService service,
        IFacilityService facilityService,
        IUserService userService,
        IPatientService patientService)
    {
        _service = service;
        _facilityService = facilityService;
        _userService = userService;
        _patientService = patientService;
    }

    [HttpGet("{resource}")]
    public async Task<IActionResult> GetAll(
        string resource,
        [FromQuery] string? searchTerm,
        [FromQuery] long? portalId,
        CancellationToken cancellationToken)
    {
        if (IsPortalScopedResource(resource))
        {
            if (!portalId.HasValue || !HasPortalPermission(resource, "view", portalId.Value))
                return Forbid();
        }

        if (!CanAccess(resource, "view", portalId)) return Forbid();
        return Ok(await _service.GetAllAsync(resource, searchTerm, portalId, cancellationToken));
    }

    [HttpGet("{resource}/{id:long}")]
    public async Task<IActionResult> GetById(
        string resource,
        long id,
        [FromQuery] long? portalId,
        CancellationToken cancellationToken)
    {
        if (IsPortalScopedResource(resource)
            && (!portalId.HasValue || !HasPortalPermission(resource, "view", portalId.Value)))
            return Forbid();

        if (!CanAccess(resource, "view", portalId)) return Forbid();
        var record = await _service.GetByIdAsync(resource, id, cancellationToken);
        if (record is not null && string.Equals(resource, "userroles", StringComparison.OrdinalIgnoreCase)
            && ReadLongField(record.Fields, "portal_id") != portalId)
        {
            return NotFound();
        }
        if (record is not null
            && (string.Equals(resource, "userfacilities", StringComparison.OrdinalIgnoreCase)
                || string.Equals(resource, "patientaccounts", StringComparison.OrdinalIgnoreCase))
            && ReadLongField(record.Fields, "portal_id") != portalId)
        {
            return NotFound();
        }
        return record is null ? NotFound() : Ok(record);
    }

    [HttpGet("options/tabs")]
    public async Task<IActionResult> GetTabOptions(CancellationToken cancellationToken)
    {
        if (!HasPermission("authorization", "view")
            && !HasAnyPortalPermission("authorization", "view")) return Forbid();
        return Ok(await _service.GetAllAsync("tabs", null, null, cancellationToken));
    }

    [HttpGet("patientaccounts/options/patients")]
    public async Task<IActionResult> GetPatientAccountOptions(
        [FromQuery] long portalId,
        CancellationToken cancellationToken)
    {
        if (portalId <= 0
            || (!HasPortalPermission("patientaccounts", "create", portalId)
                && !HasPortalPermission("patientaccounts", "update", portalId)))
            return Forbid();

        return Ok(await _patientService.GetPatientAccountOptionsAsync(portalId, cancellationToken));
    }

    [HttpPost("{resource}")]
    public async Task<IActionResult> Create(
        string resource,
        [FromBody] AdminRecordRequestDTO request,
        [FromQuery] long? portalId,
        CancellationToken cancellationToken)
    {
        if (ReadOnlyResources.Contains(resource)) return StatusCode(StatusCodes.Status405MethodNotAllowed);
        portalId ??= ReadLongField(request.Fields, "portalId");
        if (IsPortalScopedResource(resource)
            && (!portalId.HasValue || !HasPortalPermission(resource, "create", portalId.Value)))
        {
            return Forbid();
        }
        if (!CanAccess(resource, "create", portalId)) return Forbid();
        if (string.Equals(resource, "userfacilities", StringComparison.OrdinalIgnoreCase)
            && !await FacilityBelongsToPortalAsync(request.Fields, portalId!.Value, cancellationToken))
        {
            return BadRequest(new { message = "Select a facility from the selected portal." });
        }
        if (string.Equals(resource, "userroles", StringComparison.OrdinalIgnoreCase)
            && !await OptionalFacilityBelongsToPortalAsync(request.Fields, portalId!.Value, cancellationToken))
        {
            return BadRequest(new { message = "The selected facility does not belong to the selected portal." });
        }
        if (string.Equals(resource, "patientaccounts", StringComparison.OrdinalIgnoreCase)
            && !await PatientAccountBelongsToPortalAsync(request.Fields, portalId!.Value, cancellationToken))
        {
            return BadRequest(new { message = "Select a patient and user from the selected portal and facility." });
        }

        var writeRequest = string.Equals(resource, "userfacilities", StringComparison.OrdinalIgnoreCase)
            ? WithoutPortalContext(request)
            : request;
        var record = await _service.CreateAsync(resource, writeRequest, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { resource, id = record.Id, portalId }, record);
    }

    [HttpPut("{resource}/{id:long}")]
    public async Task<IActionResult> Update(
        string resource,
        long id,
        [FromBody] AdminRecordRequestDTO request,
        [FromQuery] long? portalId,
        CancellationToken cancellationToken)
    {
        if (ReadOnlyResources.Contains(resource)) return StatusCode(StatusCodes.Status405MethodNotAllowed);
        portalId ??= ReadLongField(request.Fields, "portalId");
        if (IsPortalScopedResource(resource))
        {
            var existing = await _service.GetByIdAsync(resource, id, cancellationToken);
            if (existing is null) return NotFound();
            if (!portalId.HasValue || !HasPortalPermission(resource, "update", portalId.Value))
                return Forbid();
            if (ReadLongField(existing.Fields, "portal_id") != portalId.Value)
                return Conflict(new { message = "This assignment cannot be moved to another portal." });
        }
        if (!CanAccess(resource, "update", portalId)) return Forbid();
        if (string.Equals(resource, "userfacilities", StringComparison.OrdinalIgnoreCase)
            && !await FacilityBelongsToPortalAsync(request.Fields, portalId!.Value, cancellationToken))
        {
            return BadRequest(new { message = "Select a facility from the selected portal." });
        }
        if (string.Equals(resource, "userroles", StringComparison.OrdinalIgnoreCase)
            && !await OptionalFacilityBelongsToPortalAsync(request.Fields, portalId!.Value, cancellationToken))
        {
            return BadRequest(new { message = "The selected facility does not belong to the selected portal." });
        }
        if (string.Equals(resource, "patientaccounts", StringComparison.OrdinalIgnoreCase)
            && !await PatientAccountBelongsToPortalAsync(request.Fields, portalId!.Value, cancellationToken))
        {
            return BadRequest(new { message = "Select a patient and user from the selected portal and facility." });
        }

        var writeRequest = string.Equals(resource, "userfacilities", StringComparison.OrdinalIgnoreCase)
            ? WithoutPortalContext(request)
            : request;
        var record = await _service.UpdateAsync(resource, id, writeRequest, cancellationToken);
        return record is null ? NotFound() : Ok(record);
    }

    [HttpDelete("{resource}/{id:long}")]
    public async Task<IActionResult> Delete(
        string resource,
        long id,
        [FromQuery] long? portalId,
        CancellationToken cancellationToken)
    {
        if (ReadOnlyResources.Contains(resource)) return StatusCode(StatusCodes.Status405MethodNotAllowed);
        if (IsPortalScopedResource(resource))
        {
            var existing = await _service.GetByIdAsync(resource, id, cancellationToken);
            if (existing is null) return NotFound();
            if (!portalId.HasValue || !HasPortalPermission(resource, "delete", portalId.Value))
                return Forbid();
            if (ReadLongField(existing.Fields, "portal_id") != portalId.Value)
                return Forbid();
        }
        if (!CanAccess(resource, "delete", portalId)) return Forbid();
        return await _service.DeleteAsync(resource, id, cancellationToken) ? NoContent() : NotFound();
    }

    [HttpPost("sessions/{sessionId:long}/revoke")]
    public async Task<IActionResult> RevokeSession(long sessionId, CancellationToken cancellationToken)
    {
        if (!HasPermission("sessions", "update")) return Forbid();
        return await _service.RevokeSessionAsync(sessionId, cancellationToken) ? NoContent() : NotFound();
    }

    private static long? ReadLongField(
        IReadOnlyDictionary<string, JsonElement> fields,
        string fieldName)
    {
        if (!fields.TryGetValue(fieldName, out var value)) return null;
        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var number)) return number;
        if (value.ValueKind == JsonValueKind.String && long.TryParse(value.GetString(), out number)) return number;
        return null;
    }

    private static bool IsPortalScopedResource(string resource)
        => resource.Equals("userfacilities", StringComparison.OrdinalIgnoreCase)
            || resource.Equals("userroles", StringComparison.OrdinalIgnoreCase)
            || resource.Equals("patientaccounts", StringComparison.OrdinalIgnoreCase);

    private async Task<bool> PatientAccountBelongsToPortalAsync(
        IReadOnlyDictionary<string, JsonElement> fields,
        long portalId,
        CancellationToken cancellationToken)
    {
        var userId = ReadLongField(fields, "userId");
        var facilityId = ReadLongField(fields, "facilityId");
        var patientId = ReadLongField(fields, "patientId");
        if (!userId.HasValue || !facilityId.HasValue || !patientId.HasValue
            || !await FacilityBelongsToPortalAsync(fields, portalId, cancellationToken))
        {
            return false;
        }

        var user = await _userService.GetUserByIdAsync(userId.Value, cancellationToken);
        if (user is null
            || user.PortalId != portalId
            || !user.IsActive
            || user.IsLocked
            || !(await _userService.GetUserRoleNamesAsync(userId.Value, cancellationToken))
                .Any(role => string.Equals(role, "Patient", StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        var patient = await _patientService.GetPatientByIdAsync(
            patientId.Value, portalId, facilityId.Value, cancellationToken);
        return patient.Success && patient.Data is { IsActive: true };
    }

    private bool CanAccess(string resource, string action, long? portalId)
        => portalId.HasValue
            ? HasPortalPermission(resource, action, portalId.Value)
            : HasPermission(resource, action);

    private async Task<bool> FacilityBelongsToPortalAsync(
        IReadOnlyDictionary<string, JsonElement> fields,
        long portalId,
        CancellationToken cancellationToken)
    {
        var facilityId = ReadLongField(fields, "facilityId");
        if (!facilityId.HasValue) return false;
        var facility = await _facilityService.GetFacilityByIdAsync(facilityId.Value, cancellationToken);
        return facility is not null && facility.PortalId == portalId;
    }

    private async Task<bool> OptionalFacilityBelongsToPortalAsync(
        IReadOnlyDictionary<string, JsonElement> fields,
        long portalId,
        CancellationToken cancellationToken)
    {
        var facilityId = ReadLongField(fields, "facilityId");
        if (!facilityId.HasValue) return true;
        var facility = await _facilityService.GetFacilityByIdAsync(facilityId.Value, cancellationToken);
        return facility is not null && facility.PortalId == portalId;
    }

    private static AdminRecordRequestDTO WithoutPortalContext(AdminRecordRequestDTO request)
        => new()
        {
            Fields = request.Fields
                .Where(field => !string.Equals(field.Key, "portalId", StringComparison.OrdinalIgnoreCase))
                .ToDictionary(field => field.Key, field => field.Value, StringComparer.OrdinalIgnoreCase)
        };

    private static long? ReadLongField(IReadOnlyDictionary<string, object?> fields, string fieldName)
    {
        var field = fields.FirstOrDefault(pair =>
            string.Equals(pair.Key, fieldName, StringComparison.OrdinalIgnoreCase));
        return field.Value is null || field.Key is null ? null : Convert.ToInt64(field.Value);
    }
}
