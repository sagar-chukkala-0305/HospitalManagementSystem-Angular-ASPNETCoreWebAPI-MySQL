using System.ComponentModel.DataAnnotations;

namespace HospitalManagement.DTO.Provider;

public class ProviderDTO
{
    public long ProviderId { get; set; }
    public long PortalId { get; set; }
    public long FacilityId { get; set; }
    public string FacilityName { get; set; } = string.Empty;
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string Specialty { get; set; } = string.Empty;
    public string Npi { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public DateTime CreatedOn { get; set; }
    public DateTime? UpdatedOn { get; set; }
}

public sealed class ProviderListRequestDTO
{
    [Range(1, long.MaxValue)]
    public long PortalId { get; set; }

    [Range(1, long.MaxValue)]
    public long FacilityId { get; set; }

    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public string SearchTerm { get; set; } = string.Empty;
}

public sealed record ProviderWriteRequestDTO
{
    [Range(1, long.MaxValue)]
    public long PortalId { get; init; }

    [Range(1, long.MaxValue)]
    public long FacilityId { get; init; }

    [Required, StringLength(100)]
    public string FirstName { get; init; } = string.Empty;

    [Required, StringLength(100)]
    public string LastName { get; init; } = string.Empty;

    [StringLength(120)]
    public string Specialty { get; init; } = string.Empty;

    [StringLength(20)]
    public string Npi { get; init; } = string.Empty;

    [StringLength(30)]
    public string Phone { get; init; } = string.Empty;

    [EmailAddress, StringLength(254)]
    public string Email { get; init; } = string.Empty;

    public bool IsActive { get; init; } = true;
}
