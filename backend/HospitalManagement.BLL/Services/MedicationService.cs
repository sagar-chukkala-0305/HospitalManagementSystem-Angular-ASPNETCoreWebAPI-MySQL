using HospitalManagement.BLL.Interfaces;
using HospitalManagement.DAL.Interfaces;
using HospitalManagement.DTO.Common;
using HospitalManagement.DTO.Medication;

namespace HospitalManagement.BLL.Services;

public sealed class MedicationService : IMedicationService
{
    private readonly IMedicationRepository _medicationRepository;

    public MedicationService(IMedicationRepository medicationRepository)
    {
        _medicationRepository = medicationRepository;
    }

    public Task<List<MedicationDTO>> GetMedicationsAsync(
        long portalId,
        long facilityId,
        long? patientId,
        CancellationToken cancellationToken)
        => _medicationRepository.GetMedicationsAsync(
            portalId, facilityId, patientId, cancellationToken);

    public Task<ApiResponse<MedicationListResponseDTO>> GetMedicationListAsync(
        MedicationListRequestDTO request,
        CancellationToken cancellationToken)
        => _medicationRepository.GetMedicationListAsync(request, cancellationToken);

    public Task<ApiResponse<MedicationDTO>> GetMedicationByIdAsync(
        long medicationId,
        long portalId,
        long facilityId,
        CancellationToken cancellationToken)
        => _medicationRepository.GetMedicationByIdAsync(
            medicationId, portalId, facilityId, cancellationToken);

    public Task<ApiResponse<MedicationDTO>> CreateMedicationAsync(
        MedicationWriteRequestDTO request,
        CancellationToken cancellationToken)
        => _medicationRepository.CreateMedicationAsync(request, cancellationToken);

    public Task<ApiResponse<MedicationDTO>> UpdateMedicationAsync(
        long medicationId,
        MedicationWriteRequestDTO request,
        CancellationToken cancellationToken)
        => _medicationRepository.UpdateMedicationAsync(
            medicationId, request, cancellationToken);

    public Task<ApiResponse<MedicationDTO>> DiscontinueMedicationAsync(
        long medicationId,
        long portalId,
        long facilityId,
        CancellationToken cancellationToken)
        => _medicationRepository.DiscontinueMedicationAsync(
            medicationId, portalId, facilityId, cancellationToken);
}
