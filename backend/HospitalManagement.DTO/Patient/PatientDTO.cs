namespace HospitalManagement.DTO.Patient;

public class PatientDTO
{
    public long PatientId { get; set; }
    public long PortalId { get; set; }
    public long FacilityId { get; set; }
    public string MedicalRecordNumber { get; set; } = string.Empty;
    public string FullName => string.Join(" ", new[] { FirstName, LastName }.Where(name => !string.IsNullOrWhiteSpace(name)));
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string MiddleName { get; set; } = string.Empty;
    public string Ssn { get; set; } = string.Empty;
    public DateTime? Dob { get; set; }
    public string Gender { get; set; } = string.Empty;
    public string Race { get; set; } = string.Empty;
    public string MaritalStatus { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string AddressLine1 { get; set; } = string.Empty;
    public string AddressLine2 { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string State { get; set; } = string.Empty;
    public string ZipCode { get; set; } = string.Empty;
    public string PostalCode { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string EmergencyContactName { get; set; } = string.Empty;
    public string EmergencyContactPhone { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public DateTime? CreatedOn { get; set; }
    public DateTime? UpdatedOn { get; set; }
}

public sealed class PatientAccountOptionDTO
{
    public long PatientId { get; set; }
    public long FacilityId { get; set; }
    public string MedicalRecordNumber { get; set; } = string.Empty;
    public string PatientName { get; set; } = string.Empty;
    public string Label => $"{PatientName} — MRN {MedicalRecordNumber} (Facility #{FacilityId})";
}

public class PatientListRequestDTO
{
    public long PortalId { get; set; }
    public long FacilityId { get; set; }
    public long? PatientId { get; set; }
    public int PageNumber { get; set; } = 1;
    public int PageSize { get; set; } = 10;
    public string SearchTerm { get; set; } = string.Empty;
}

public class PatientListResponseDTO
{
    public List<PatientDTO> Patients { get; set; } = new();
    public List<PatientDTO> Items { get; set; } = new();
    public int TotalCount { get; set; }
    public int PageNumber { get; set; }
    public int PageSize { get; set; }
    public int TotalPages { get; set; }
}