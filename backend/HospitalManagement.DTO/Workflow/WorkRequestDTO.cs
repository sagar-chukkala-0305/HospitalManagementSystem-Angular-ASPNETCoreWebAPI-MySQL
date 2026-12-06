using System.ComponentModel.DataAnnotations;

namespace HospitalManagement.DTO.Workflow;

public sealed class WorkRequestDTO
{
    public long RequestId { get; set; }
    public long PortalId { get; set; }
    public long FacilityId { get; set; }
    public long PatientId { get; set; }
    public string PatientName { get; set; } = string.Empty;
    public long? ProviderId { get; set; }
    public string? ProviderName { get; set; }
    public string RequestName { get; set; } = string.Empty;
    public string? Details { get; set; }
    public string Status { get; set; } = string.Empty;
    public long RequestedByUserId { get; set; }
    public long? ProcessedByUserId { get; set; }
    public DateTime CreatedOn { get; set; }
    public DateTime? ProcessedOn { get; set; }
}

public sealed class WorkRequestOptionDTO
{
    public long Id { get; set; }
    public string Label { get; set; } = string.Empty;
}

public sealed class WorkRequestOptionsDTO
{
    public IReadOnlyList<WorkRequestOptionDTO> Patients { get; set; } = [];
    public IReadOnlyList<WorkRequestOptionDTO> Providers { get; set; } = [];
}

public sealed class CreateWorkRequestDTO
{
    [Range(1, long.MaxValue)]
    public long PortalId { get; set; }

    [Range(1, long.MaxValue)]
    public long FacilityId { get; set; }

    [Range(1, long.MaxValue)]
    public long PatientId { get; set; }

    [Range(1, long.MaxValue)]
    public long? ProviderId { get; set; }

    [Required, StringLength(200)]
    public string RequestName { get; set; } = string.Empty;

    [StringLength(4000)]
    public string? Details { get; set; }
}

public sealed class UpdateWorkRequestStatusDTO
{
    [Required]
    public string Status { get; set; } = string.Empty;
}
