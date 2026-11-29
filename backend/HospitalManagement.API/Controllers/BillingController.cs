using HospitalManagement.BLL.Interfaces;
using HospitalManagement.DTO.Auth;
using HospitalManagement.DTO.Billing;
using HospitalManagement.DTO.Common;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HospitalManagement.API.Controllers;

[ApiController]
[Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
[Route("api/[controller]")]
public sealed class BillingController : AdministrationControllerBase
{
    private readonly IBillingService _billingService;
    private readonly IUserService _userService;

    public BillingController(IBillingService billingService, IUserService userService)
    {
        _billingService = billingService;
        _userService = userService;
    }

    /// <summary>Searches bills in the selected facility.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<BillingListResponseDTO>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetBills(
        [FromQuery] long portalId,
        [FromQuery] long facilityId,
        [FromQuery] int pageNumber,
        [FromQuery] int pageSize,
        [FromQuery] string? searchTerm,
        CancellationToken cancellationToken)
    {
        if (!await HasAccessAsync(portalId, facilityId, "view", cancellationToken))
        {
            return Forbid();
        }

        var result = await _billingService.GetBillsAsync(
            new BillingListRequestDTO(portalId, facilityId, pageNumber, pageSize, searchTerm),
            cancellationToken);
        return result.Success ? Ok(result) : BadRequest(result);
    }

    /// <summary>Returns patient and encounter choices for billing in the selected facility.</summary>
    [HttpGet("options")]
    [ProducesResponseType(typeof(ApiResponse<BillingOptionsDTO>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetOptions(
        [FromQuery] long portalId,
        [FromQuery] long facilityId,
        CancellationToken cancellationToken)
    {
        if (!await HasAccessAsync(portalId, facilityId, "view", cancellationToken))
        {
            return Forbid();
        }

        var result = await _billingService.GetOptionsAsync(
            portalId, facilityId, cancellationToken);
        return result.Success ? Ok(result) : BadRequest(result);
    }

    /// <summary>Returns one bill in the selected facility.</summary>
    [HttpGet("{id:long}")]
    [ProducesResponseType(typeof(ApiResponse<BillingDTO>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetById(
        long id,
        [FromQuery] long portalId,
        [FromQuery] long facilityId,
        CancellationToken cancellationToken)
    {
        if (!await HasAccessAsync(portalId, facilityId, "view", cancellationToken))
        {
            return Forbid();
        }

        var result = await _billingService.GetBillByIdAsync(
            id, portalId, facilityId, cancellationToken);
        return result.Success ? Ok(result) : NotFound(result);
    }

    /// <summary>Creates a bill for a patient in the selected facility.</summary>
    [HttpPost]
    [ProducesResponseType(typeof(ApiResponse<BillingDTO>), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Create(
        [FromBody] BillingWriteRequestDTO request,
        CancellationToken cancellationToken)
    {
        if (!await HasAccessAsync(
            request.PortalId, request.FacilityId, "create", cancellationToken))
        {
            return Forbid();
        }

        var result = await _billingService.CreateBillAsync(request, cancellationToken);
        if (!result.Success || result.Data is null)
        {
            return BadRequest(result);
        }

        return CreatedAtAction(
            nameof(GetById),
            new
            {
                id = result.Data.BillId,
                portalId = request.PortalId,
                facilityId = request.FacilityId
            },
            result);
    }

    /// <summary>Updates an unpaid bill in the selected facility.</summary>
    [HttpPut("{id:long}")]
    [ProducesResponseType(typeof(ApiResponse<BillingDTO>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Update(
        long id,
        [FromBody] BillingWriteRequestDTO request,
        CancellationToken cancellationToken)
    {
        if (!await HasAccessAsync(
            request.PortalId, request.FacilityId, "update", cancellationToken))
        {
            return Forbid();
        }

        var existing = await _billingService.GetBillByIdAsync(
            id, request.PortalId, request.FacilityId, cancellationToken);
        if (!existing.Success || existing.Data is null)
        {
            return NotFound(existing);
        }
        if (existing.Data.AmountPaid > 0
            || string.Equals(existing.Data.Status, "Paid", StringComparison.OrdinalIgnoreCase)
            || string.Equals(existing.Data.Status, "Cancelled", StringComparison.OrdinalIgnoreCase))
        {
            return Conflict(ApiResponse.Fail(
                "Bills with payments or a closed status cannot be edited."));
        }

        var result = await _billingService.UpdateBillAsync(id, request, cancellationToken);
        return result.Success ? Ok(result) : BadRequest(result);
    }

    /// <summary>Cancels an unpaid bill while retaining its financial history.</summary>
    [HttpDelete("{id:long}")]
    [ProducesResponseType(typeof(ApiResponse<BillingDTO>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Cancel(
        long id,
        [FromQuery] long portalId,
        [FromQuery] long facilityId,
        CancellationToken cancellationToken)
    {
        if (!await HasAccessAsync(portalId, facilityId, "delete", cancellationToken))
        {
            return Forbid();
        }

        var existing = await _billingService.GetBillByIdAsync(
            id, portalId, facilityId, cancellationToken);
        if (!existing.Success)
        {
            return NotFound(existing);
        }

        var result = await _billingService.CancelBillAsync(
            id, portalId, facilityId, cancellationToken);
        return result.Success ? Ok(result) : Conflict(result);
    }

    private async Task<bool> HasAccessAsync(
        long portalId,
        long facilityId,
        string action,
        CancellationToken cancellationToken)
    {
        if (!HasPermission("bills", action, portalId)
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
