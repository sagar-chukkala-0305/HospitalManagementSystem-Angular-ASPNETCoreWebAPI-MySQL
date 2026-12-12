using System.ComponentModel.DataAnnotations;

namespace HospitalManagement.DTO.Appointment;

public class AppointmentDTO
{
    public long AppointmentId { get; set; }
    public long PortalId { get; set; }
    public long FacilityId { get; set; }
    public string FacilityName { get; set; } = string.Empty;
    public long PatientId { get; set; }
    public string PatientName { get; set; } = string.Empty;
    public long ProviderId { get; set; }
    public string ProviderName { get; set; } = string.Empty;
    public DateTime AppointmentDate { get; set; }
    public string AppointmentType { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
    public string Status { get; set; } = "Scheduled";
    public string Notes { get; set; } = string.Empty;
    public DateTime CreatedOn { get; set; }
    public DateTime? UpdatedOn { get; set; }
}

public class AppointmentListResponseDTO
{
    public List<AppointmentDTO> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public int TotalPages => (int)Math.Ceiling((double)TotalCount / PageSize);
}

/// <summary>Fields required to create or update an appointment in one facility.</summary>
public sealed record AppointmentWriteRequestDTO
{
    [Range(1, long.MaxValue)]
    public long PortalId { get; init; }

    [Range(1, long.MaxValue)]
    public long FacilityId { get; init; }

    [Range(1, long.MaxValue)]
    public long PatientId { get; init; }

    [Range(1, long.MaxValue)]
    public long ProviderId { get; init; }

    [Required]
    public DateTime AppointmentDate { get; init; }

    [Required, StringLength(100)]
    public string AppointmentType { get; init; } = string.Empty;

    [Required, StringLength(500)]
    public string Reason { get; init; } = string.Empty;

    [Required, StringLength(40)]
    public string Status { get; init; } = "Scheduled";

    [StringLength(2000)]
    public string Notes { get; init; } = string.Empty;
}

/// <summary>Paginated appointment search criteria scoped to one portal facility.</summary>
public class AppointmentListRequestDTO
{
    public long PortalId { get; set; }
    public long FacilityId { get; set; }
    public DateTime? AppointmentDate { get; set; }
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public string SearchTerm { get; set; } = string.Empty;
}