using HospitalManagement.DTO.Common;
using HospitalManagement.DTO.Patient;

namespace HospitalManagement.DAL.Interfaces;

public interface IPatientRepository
{
    Task<IReadOnlyList<PatientAccountOptionDTO>> GetPatientAccountOptionsAsync(
        long portalId,
        CancellationToken cancellationToken);

    Task<ApiResponse<PatientDTO>> CreatePatientAsync(PatientDTO patient, CancellationToken cancellationToken);
    Task<ApiResponse<PatientDTO>> GetPatientByIdAsync(long patientId, long portalId, long facilityId, CancellationToken cancellationToken);
    Task<ApiResponse<PatientDTO>> UpdatePatientAsync(PatientDTO patient, CancellationToken cancellationToken);
    Task<ApiResponse<PatientDTO>> DeletePatientAsync(long patientId, long portalId, long facilityId, CancellationToken cancellationToken);
    Task<ApiResponse<PatientListResponseDTO>> GetPatientsAsync(PatientListRequestDTO request, CancellationToken cancellationToken);
}