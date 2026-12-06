using HospitalManagement.BLL.Interfaces;
using HospitalManagement.DTO.Auth;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

namespace HospitalManagement.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly IUserService _userService;
    private readonly IFacilityService _facilityService;
    private readonly ILogger<AuthController> _logger;
    private readonly IConfiguration _configuration;

    public AuthController(
        IUserService userService,
        IFacilityService facilityService,
        ILogger<AuthController> logger,
        IConfiguration configuration)
    {
        _userService = userService;
        _facilityService = facilityService;
        _logger = logger;
        _configuration = configuration;
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login(
        [FromBody] LoginRequestDTO request,
        CancellationToken cancellationToken)
    {
        _logger.LogInformation("Login request received.");
        var result = await _userService.LoginAsync(request, cancellationToken);
        if (result == null || !result.Success)
        {
            _logger.LogWarning("Login request was rejected.");
            return Unauthorized(new { success = false, message = "Invalid username or password" });
        }

        var jwtSettings = _configuration.GetSection("Jwt");
        var signingKey = jwtSettings["Key"]
            ?? throw new InvalidOperationException("Jwt:Key is not configured.");
        var now = DateTimeOffset.UtcNow;
        var expiration = now.AddMinutes(request.RememberMe ? 60 * 24 * 7 : 60);
        var tokenId = Guid.NewGuid().ToString("N");
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, result.UserId.ToString()),
            new(ClaimTypes.Name, result.Username),
            new(JwtRegisteredClaimNames.Jti, tokenId)
        };
        claims.AddRange((await _userService.GetUserRoleNamesAsync(
                result.UserId,
                cancellationToken))
            .Select(role => new Claim(ClaimTypes.Role, role)));
        claims.AddRange(result.Portals.Select(portal =>
            new Claim("portal_id", portal.PortalId.ToString())));
        claims.AddRange((await _userService.GetPatientAccountMappingsAsync(
                result.UserId,
                cancellationToken))
            .Select(mapping => new Claim(
                "patient_account",
                $"{mapping.PortalId}:{mapping.FacilityId}:{mapping.PatientId}")));
        var facilities = new List<FacilityDTO>();
        foreach (var portal in result.Portals)
        {
            facilities.AddRange(await _facilityService.GetFacilitiesAsync(
                userId: null,
                portalId: portal.PortalId,
                includeInactive: false,
                searchTerm: null,
                cancellationToken));
        }
        claims.AddRange(facilities.Select(facility =>
            new Claim("facility_id", facility.FacilityId.ToString())));
        claims.AddRange((await _userService.GetAuthorizationPermissionsAsync(
                result.UserId,
                cancellationToken))
            .Select(permission => new Claim("permission", permission)));

        var token = new JwtSecurityToken(
            issuer: jwtSettings["Issuer"],
            audience: jwtSettings["Audience"],
            claims: claims,
            notBefore: now.UtcDateTime,
            expires: expiration.UtcDateTime,
            signingCredentials: new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)),
                SecurityAlgorithms.HmacSha256));

        result.Token = new JwtSecurityTokenHandler().WriteToken(token);
        result.Expiration = expiration;
        await _userService.CreateSessionAsync(
            result.UserId,
            tokenId,
            expiration.UtcDateTime,
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            Request.Headers["User-Agent"].ToString(),
            cancellationToken);

        _logger.LogInformation("Login succeeded for user ID {UserId}.", result.UserId);
        return Ok(result);
    }

    [HttpGet("portals")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    public async Task<IActionResult> GetPortals(CancellationToken cancellationToken)
    {
        var userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!long.TryParse(userIdValue, out var userId))
        {
            return Unauthorized();
        }

        var portals = await _userService.GetUserPortalsAsync(userId, cancellationToken);
        return Ok(portals);
    }

    [HttpPost("select-facility")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    public async Task<IActionResult> SelectFacility(
        [FromBody] SelectFacilityRequestDTO request,
        CancellationToken cancellationToken)
    {
        var userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!long.TryParse(userIdValue, out var userId)
            || !User.Claims.Any(claim =>
                claim.Type == "portal_id" && claim.Value == request.PortalId.ToString()))
        {
            return Forbid();
        }

        var isPatient = User.IsInRole("Patient");
        var patientMapping = isPatient
            ? (await _userService.GetPatientAccountMappingsAsync(userId, cancellationToken))
                .FirstOrDefault(mapping =>
                    mapping.PortalId == request.PortalId
                    && mapping.FacilityId == request.FacilityId)
            : default;
        if ((isPatient && patientMapping == default)
            || !await _userService.SelectFacilityAsync(userId, request, cancellationToken))
        {
            return Forbid();
        }
        var tokenId = User.FindFirstValue(JwtRegisteredClaimNames.Jti);
        if (string.IsNullOrWhiteSpace(tokenId)
            || !await _userService.UpdateSessionContextAsync(userId, tokenId, request, cancellationToken))
        {
            return Forbid();
        }

        return Ok(new { request.PortalId, request.FacilityId });
    }

    [HttpPost("logout")]
    [Authorize(AuthenticationSchemes = JwtBearerDefaults.AuthenticationScheme)]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        var tokenId = User.FindFirstValue(JwtRegisteredClaimNames.Jti);
        if (!string.IsNullOrWhiteSpace(tokenId))
        {
            await _userService.RevokeSessionAsync(tokenId, cancellationToken);
        }

        return Ok(new { success = true, message = "Logged out successfully" });
    }
}