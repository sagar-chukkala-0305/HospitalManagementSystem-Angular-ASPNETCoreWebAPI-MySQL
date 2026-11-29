using System.ComponentModel.DataAnnotations;

namespace HospitalManagement.DTO.Billing;

/// <summary>Represents a facility-scoped patient bill.</summary>
public sealed record BillingDTO(
    long BillId,
    long PortalId,
    long FacilityId,
    string FacilityName,
    long PatientId,
    string PatientName,
    long? EncounterId,
    DateTime? EncounterDate,
    string? ProviderName,
    long? AppointmentId,
    DateTime? AppointmentDate,
    string BillNumber,
    DateTime BillDate,
    decimal Subtotal,
    decimal TaxAmount,
    decimal DiscountAmount,
    decimal TotalAmount,
    decimal AmountPaid,
    decimal BalanceAmount,
    string Status);

/// <summary>Paginated billing search results.</summary>
public sealed record BillingListResponseDTO(
    IReadOnlyList<BillingDTO> Items,
    int TotalCount,
    int PageNumber,
    int PageSize)
{
    public int TotalPages => PageSize <= 0
        ? 0
        : (int)Math.Ceiling((double)TotalCount / PageSize);
}

/// <summary>Billing list criteria scoped to one portal facility.</summary>
public sealed record BillingListRequestDTO(
    long PortalId,
    long FacilityId,
    int PageNumber,
    int PageSize,
    string? SearchTerm);

/// <summary>Payload for creating or updating an unpaid bill.</summary>
public sealed record BillingWriteRequestDTO
{
    [Range(1, long.MaxValue)]
    public long PortalId { get; init; }

    [Range(1, long.MaxValue)]
    public long FacilityId { get; init; }

    [Range(1, long.MaxValue)]
    public long PatientId { get; init; }

    [Range(1, long.MaxValue)]
    public long? EncounterId { get; init; }

    [Required, StringLength(50)]
    public string BillNumber { get; init; } = string.Empty;

    [Required]
    public DateTime BillDate { get; init; }

    [Range(typeof(decimal), "0", "9999999999.99")]
    public decimal Subtotal { get; init; }

    [Range(typeof(decimal), "0", "9999999999.99")]
    public decimal TaxAmount { get; init; }

    [Range(typeof(decimal), "0", "9999999999.99")]
    public decimal DiscountAmount { get; init; }

    [Range(typeof(decimal), "0", "9999999999.99")]
    public decimal AmountPaid { get; init; }

    [Required, StringLength(40)]
    public string Status { get; init; } = "Pending";
}

/// <summary>Patient and encounter choices available for billing in one facility.</summary>
public sealed record BillingOptionsDTO(
    IReadOnlyList<BillingOptionDTO> Patients,
    IReadOnlyList<BillingOptionDTO> Encounters);

/// <summary>A patient or encounter choice presented in the billing form.</summary>
public sealed record BillingOptionDTO(
    long Id,
    string Label,
    long? PatientId = null);
