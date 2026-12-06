using HospitalManagement.BLL.Interfaces;
using HospitalManagement.DAL.Interfaces;
using HospitalManagement.DTO.Common;
using HospitalManagement.DTO.Patient;

namespace HospitalManagement.BLL.Services;

public sealed class PatientService : IPatientService
{
    private readonly IPatientRepository _patientRepository;

    public PatientService(IPatientRepository patientRepository)
    {
        _patientRepository = patientRepository;
    }

    public Task<IReadOnlyList<PatientAccountOptionDTO>> GetPatientAccountOptionsAsync(
        long portalId,
        CancellationToken cancellationToken)
        => _patientRepository.GetPatientAccountOptionsAsync(portalId, cancellationToken);

    public Task<ApiResponse<PatientDTO>> CreatePatientAsync(
        PatientDTO patient,
        CancellationToken cancellationToken)
        => _patientRepository.CreatePatientAsync(patient, cancellationToken);

    public Task<ApiResponse<PatientDTO>> GetPatientByIdAsync(
        long patientId,
        long portalId,
        long facilityId,
        CancellationToken cancellationToken)
        => _patientRepository.GetPatientByIdAsync(patientId, portalId, facilityId, cancellationToken);

    public Task<ApiResponse<PatientDTO>> UpdatePatientAsync(
        PatientDTO patient,
        CancellationToken cancellationToken)
        => _patientRepository.UpdatePatientAsync(patient, cancellationToken);

    public Task<ApiResponse<PatientDTO>> DeletePatientAsync(
        long patientId,
        long portalId,
        long facilityId,
        CancellationToken cancellationToken)
        => _patientRepository.DeletePatientAsync(patientId, portalId, facilityId, cancellationToken);

    public Task<ApiResponse<PatientListResponseDTO>> GetPatientsAsync(
        PatientListRequestDTO request,
        CancellationToken cancellationToken)
        => _patientRepository.GetPatientsAsync(request, cancellationToken);
}
