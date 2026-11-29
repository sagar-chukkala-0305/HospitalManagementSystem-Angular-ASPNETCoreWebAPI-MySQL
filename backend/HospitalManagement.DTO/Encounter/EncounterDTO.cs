using System.ComponentModel.DataAnnotations;

namespace HospitalManagement.DTO.Encounter;

/// <summary>Encounter details including facility-scoped patient, provider, and appointment labels.</summary>
public sealed record EncounterDTO
{
    public long EncounterId { get; init; }
    public long PortalId { get; init; }
    public long FacilityId { get; init; }
    public string FacilityName { get; init; } = string.Empty;
    public long PatientId { get; init; }
    public string PatientName { get; init; } = string.Empty;
    public long ProviderId { get; init; }
    public string ProviderName { get; init; } = string.Empty;
    public long? AppointmentId { get; init; }
    public DateTime? AppointmentDate { get; init; }
    public DateTime EncounterDate { get; init; }
    public string ChiefComplaint { get; init; } = string.Empty;
    public string Diagnosis { get; init; } = string.Empty;
    public string ClinicalNotes { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public DateTime CreatedOn { get; init; }
    public DateTime? UpdatedOn { get; init; }
}

/// <summary>A page of encounter records for one selected facility.</summary>
public sealed record EncounterListResponseDTO(
    IReadOnlyList<EncounterDTO> Items,
    int TotalCount,
    int PageNumber,
    int PageSize)
{
    public int TotalPages => PageSize <= 0
        ? 0
        : (int)Math.Ceiling((double)TotalCount / PageSize);
}

/// <summary>Search criteria for encounters in one portal facility.</summary>
public sealed record EncounterListRequestDTO
{
    [Range(1, long.MaxValue)]
    public long PortalId { get; init; }

    [Range(1, long.MaxValue)]
    public long FacilityId { get; init; }

    [Range(1, long.MaxValue)]
    public long? PatientId { get; init; }

    [Range(1, int.MaxValue)]
    public int PageNumber { get; init; } = 1;

    [Range(1, 100)]
    public int PageSize { get; init; } = 50;

    [StringLength(200)]
    public string? SearchTerm { get; init; }
}

/// <summary>Fields used to create or update an encounter in the selected facility.</summary>
public sealed record EncounterWriteRequestDTO
{
    [Range(1, long.MaxValue)]
    public long PortalId { get; init; }

    [Range(1, long.MaxValue)]
    public long FacilityId { get; init; }

    [Range(1, long.MaxValue)]
    public long PatientId { get; init; }

    [Range(1, long.MaxValue)]
    public long ProviderId { get; init; }

    [Range(1, long.MaxValue)]
    public long? AppointmentId { get; init; }

    [Required]
    public DateTime EncounterDate { get; init; }

    [Required, StringLength(500)]
    public string ChiefComplaint { get; init; } = string.Empty;

    [StringLength(10000)]
    public string Diagnosis { get; init; } = string.Empty;

    [StringLength(20000)]
    public string ClinicalNotes { get; init; } = string.Empty;

    [Required, StringLength(40)]
    public string Status { get; init; } = "Open";
}
