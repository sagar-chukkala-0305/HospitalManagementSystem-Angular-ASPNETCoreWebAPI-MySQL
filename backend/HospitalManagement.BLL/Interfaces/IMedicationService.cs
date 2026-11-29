using HospitalManagement.DTO.Common;
using HospitalManagement.DTO.Medication;

namespace HospitalManagement.BLL.Interfaces;

public interface IMedicationService
{
    Task<List<MedicationDTO>> GetMedicationsAsync(
        long portalId,
        long facilityId,
        long? patientId,
        CancellationToken cancellationToken);

    Task<ApiResponse<MedicationListResponseDTO>> GetMedicationListAsync(
        MedicationListRequestDTO request,
        CancellationToken cancellationToken);

    Task<ApiResponse<MedicationDTO>> GetMedicationByIdAsync(
        long medicationId,
        long portalId,
        long facilityId,
        CancellationToken cancellationToken);

    Task<ApiResponse<MedicationDTO>> CreateMedicationAsync(
        MedicationWriteRequestDTO request,
        CancellationToken cancellationToken);

    Task<ApiResponse<MedicationDTO>> UpdateMedicationAsync(
        long medicationId,
        MedicationWriteRequestDTO request,
        CancellationToken cancellationToken);

    Task<ApiResponse<MedicationDTO>> DiscontinueMedicationAsync(
        long medicationId,
        long portalId,
        long facilityId,
        CancellationToken cancellationToken);
}
