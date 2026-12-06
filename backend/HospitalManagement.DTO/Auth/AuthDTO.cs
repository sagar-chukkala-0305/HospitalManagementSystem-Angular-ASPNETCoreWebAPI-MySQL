using System.ComponentModel.DataAnnotations;

namespace HospitalManagement.DTO.Auth;

public class LoginRequestDTO
{
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public bool RememberMe { get; set; }
}

public class LoginResponseDTO
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public string Token { get; set; } = string.Empty;
    public long UserId { get; set; }
    public string Username { get; set; } = string.Empty;
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public long? PortalId { get; set; }
    public List<PortalDTO> Portals { get; set; } = new();
    public string SelectedPortal { get; set; } = string.Empty;
    public DateTimeOffset Expiration { get; set; }
}

public class PortalDTO
{
    public long PortalId { get; set; }
    public string PortalName { get; set; } = string.Empty;
    public string PortalAlias { get; set; } = string.Empty;
    public bool IsActive { get; set; }
}

public class FacilityDTO
{
    public long FacilityId { get; set; }
    public long PortalId { get; set; }
    public string FacilityName { get; set; } = string.Empty;
    public string FacilityCode { get; set; } = string.Empty;
    public string? AddressLine1 { get; set; }
    public string? AddressLine2 { get; set; }
    public string? City { get; set; }
    public string? State { get; set; }
    public string? PostalCode { get; set; }
    public string? Phone { get; set; }
    public bool IsActive { get; set; }
}

public class UserSummaryDTO
{
    public long UserId { get; set; }
    public string Username { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public long? PortalId { get; set; }
    public string? PortalName { get; set; }
    public bool IsActive { get; set; }
    public bool IsLocked { get; set; }
}

public class CreateUserRequestDTO
{
    [Required, StringLength(100)]
    public string Username { get; set; } = string.Empty;

    [Required, EmailAddress, StringLength(254)]
    public string Email { get; set; } = string.Empty;

    [Required, MinLength(8), StringLength(72)]
    public string Password { get; set; } = string.Empty;

    [Required, StringLength(100)]
    public string FirstName { get; set; } = string.Empty;

    [Required, StringLength(100)]
    public string LastName { get; set; } = string.Empty;

    [StringLength(30)]
    public string? Phone { get; set; }

    [Required, Range(0, int.MaxValue)]
    public int? PortalId { get; set; }
}

public class UpdateUserRequestDTO
{
    [Required, StringLength(100)]
    public string Username { get; set; } = string.Empty;

    [Required, EmailAddress, StringLength(254)]
    public string Email { get; set; } = string.Empty;

    [Required, StringLength(100)]
    public string FirstName { get; set; } = string.Empty;

    [Required, StringLength(100)]
    public string LastName { get; set; } = string.Empty;

    [StringLength(30)]
    public string? Phone { get; set; }

    [Required, Range(0, int.MaxValue)]
    public int? PortalId { get; set; }

    public bool IsActive { get; set; }
    public bool IsLocked { get; set; }

    [MinLength(8), StringLength(72)]
    public string? Password { get; set; }
}

public class CreateFacilityRequestDTO
{
    [Range(1, long.MaxValue)]
    public long PortalId { get; set; }

    [Required, StringLength(180)]
    public string FacilityName { get; set; } = string.Empty;

    [StringLength(50)]
    public string? FacilityCode { get; set; }

    [StringLength(200)]
    public string? AddressLine1 { get; set; }

    [StringLength(200)]
    public string? AddressLine2 { get; set; }

    [StringLength(100)]
    public string? City { get; set; }

    [StringLength(100)]
    public string? State { get; set; }

    [StringLength(20)]
    public string? PostalCode { get; set; }

    [StringLength(30)]
    public string? Phone { get; set; }

    public bool IsActive { get; set; } = true;
}

public class UpdateFacilityRequestDTO
{
    [Range(1, long.MaxValue)]
    public long PortalId { get; set; }

    [Required, StringLength(180)]
    public string FacilityName { get; set; } = string.Empty;

    [StringLength(50)]
    public string? FacilityCode { get; set; }

    [StringLength(200)]
    public string? AddressLine1 { get; set; }

    [StringLength(200)]
    public string? AddressLine2 { get; set; }

    [StringLength(100)]
    public string? City { get; set; }

    [StringLength(100)]
    public string? State { get; set; }

    [StringLength(20)]
    public string? PostalCode { get; set; }

    [StringLength(30)]
    public string? Phone { get; set; }

    public bool IsActive { get; set; }
}

public class SelectFacilityRequestDTO
{
    public long PortalId { get; set; }
    public long FacilityId { get; set; }
}

public class TabDTO
{
    public long TabId { get; set; }
    public string TabName { get; set; } = string.Empty;
    public string TabKey { get; set; } = string.Empty;
    public string RoutePath { get; set; } = string.Empty;
    public int DisplayOrder { get; set; }
    public bool IsDefaultDashboard { get; set; }
    public bool IsActive { get; set; }
}