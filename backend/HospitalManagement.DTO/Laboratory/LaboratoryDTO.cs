using System.ComponentModel.DataAnnotations;

namespace HospitalManagement.DTO.Laboratory;

/// <summary>Represents a facility-scoped laboratory order and result.</summary>
public sealed record LaboratoryDTO(
    long LabId,
    long PortalId,
    long FacilityId,
    string FacilityName,
    long PatientId,
    string PatientName,
    long? ProviderId,
    string? ProviderName,
    long? AppointmentId,
    DateTime? AppointmentDate,
    string LabName,
    DateTime OrderDate,
    DateTime? ResultDate,
    string? ResultValue,
    string? Units,
    string? ReferenceRange,
    string Status,
    string? Notes,
    DateTime CreatedOn,
    DateTime? UpdatedOn);

/// <summary>Paginated laboratory search results.</summary>
public sealed record LaboratoryListResponseDTO(
    IReadOnlyList<LaboratoryDTO> Items,
    int TotalCount,
    int PageNumber,
    int PageSize)
{
    public int TotalPages => PageSize <= 0
        ? 0
        : (int)Math.Ceiling((double)TotalCount / PageSize);
}

/// <summary>Laboratory list criteria scoped to one portal facility.</summary>
public sealed record LaboratoryListRequestDTO(
    long PortalId,
    long FacilityId,
    int PageNumber,
    int PageSize,
    string? SearchTerm);

/// <summary>Payload for creating or updating a laboratory order.</summary>
public sealed record LaboratoryWriteRequestDTO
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

    [Required, StringLength(200)]
    public string LabName { get; init; } = string.Empty;

    [Required]
    public DateTime OrderDate { get; init; }

    public DateTime? ResultDate { get; init; }

    [StringLength(200)]
    public string? ResultValue { get; init; }

    [StringLength(50)]
    public string? Units { get; init; }

    [StringLength(100)]
    public string? ReferenceRange { get; init; }

    [Required, StringLength(40)]
    public string Status { get; init; } = "Ordered";

    [StringLength(2000)]
    public string? Notes { get; init; }
}

/// <summary>Choice presented when linking a lab order to a patient, provider, or appointment.</summary>
public sealed record LaboratorySelectOptionDTO(
    long Id,
    string Label,
    long? PatientId = null,
    long? ProviderId = null,
    DateTime? AppointmentDate = null);

/// <summary>Active patient, provider, and appointment choices in one facility.</summary>
public sealed record LaboratoryOptionsDTO(
    IReadOnlyList<LaboratorySelectOptionDTO> Patients,
    IReadOnlyList<LaboratorySelectOptionDTO> Providers,
    IReadOnlyList<LaboratorySelectOptionDTO> Appointments);
