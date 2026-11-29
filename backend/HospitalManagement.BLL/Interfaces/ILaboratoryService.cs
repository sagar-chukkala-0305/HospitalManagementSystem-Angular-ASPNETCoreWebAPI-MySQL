using HospitalManagement.DTO.Common;
using HospitalManagement.DTO.Laboratory;

namespace HospitalManagement.BLL.Interfaces;

public interface ILaboratoryService
{
    Task<ApiResponse<LaboratoryListResponseDTO>> GetLaboratoriesAsync(
        LaboratoryListRequestDTO request,
        CancellationToken cancellationToken);

    Task<ApiResponse<LaboratoryDTO>> GetLaboratoryByIdAsync(
        long labId,
        long portalId,
        long facilityId,
        CancellationToken cancellationToken);

    Task<ApiResponse<LaboratoryOptionsDTO>> GetOptionsAsync(
        long portalId,
        long facilityId,
        CancellationToken cancellationToken);

    Task<ApiResponse<LaboratoryDTO>> CreateLaboratoryAsync(
        LaboratoryWriteRequestDTO request,
        CancellationToken cancellationToken);

    Task<ApiResponse<LaboratoryDTO>> UpdateLaboratoryAsync(
        long labId,
        LaboratoryWriteRequestDTO request,
        CancellationToken cancellationToken);

    Task<ApiResponse<LaboratoryDTO>> CancelLaboratoryAsync(
        long labId,
        long portalId,
        long facilityId,
        CancellationToken cancellationToken);
}
