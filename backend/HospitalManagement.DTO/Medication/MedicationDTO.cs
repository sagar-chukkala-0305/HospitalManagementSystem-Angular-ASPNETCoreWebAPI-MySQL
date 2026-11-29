using System.ComponentModel.DataAnnotations;

namespace HospitalManagement.DTO.Medication;

public class MedicationDTO
{
    public long MedicationId { get; set; }
    public long PortalId { get; set; }
    public long FacilityId { get; set; }
    public string FacilityName { get; set; } = string.Empty;
    public long PatientId { get; set; }
    public string PatientName { get; set; } = string.Empty;
    public long? ProviderId { get; set; }
    public string ProviderName { get; set; } = string.Empty;
    public string MedicationName { get; set; } = string.Empty;
    public string Strength { get; set; } = string.Empty;
    public string DosageForm { get; set; } = string.Empty;
    public string Dose { get; set; } = string.Empty;
    public string Route { get; set; } = string.Empty;
    public string Frequency { get; set; } = string.Empty;
    public DateTime? StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public string Status { get; set; } = "Active";
    public DateTime CreatedOn { get; set; }
}

public class MedicationListResponseDTO
{
    public List<MedicationDTO> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public int TotalPages => PageSize <= 0 ? 0 : (int)Math.Ceiling((double)TotalCount / PageSize);
}

public sealed class MedicationListRequestDTO
{
    [Range(1, long.MaxValue)]
    public long PortalId { get; set; }

    [Range(1, long.MaxValue)]
    public long FacilityId { get; set; }

    public long? PatientId { get; set; }
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public string SearchTerm { get; set; } = string.Empty;
}

public sealed record MedicationWriteRequestDTO
{
    [Range(1, long.MaxValue)]
    public long PortalId { get; init; }

    [Range(1, long.MaxValue)]
    public long FacilityId { get; init; }

    [Range(1, long.MaxValue)]
    public long PatientId { get; init; }

    [Range(1, long.MaxValue)]
    public long? ProviderId { get; init; }

    [Required, StringLength(180)]
    public string MedicationName { get; init; } = string.Empty;

    [StringLength(80)]
    public string Strength { get; init; } = string.Empty;

    [StringLength(80)]
    public string DosageForm { get; init; } = string.Empty;

    [StringLength(100)]
    public string Dose { get; init; } = string.Empty;

    [StringLength(100)]
    public string Route { get; init; } = string.Empty;

    [StringLength(100)]
    public string Frequency { get; init; } = string.Empty;

    public DateTime? StartDate { get; init; }
    public DateTime? EndDate { get; init; }

    [Required, StringLength(40)]
    public string Status { get; init; } = "Active";
}