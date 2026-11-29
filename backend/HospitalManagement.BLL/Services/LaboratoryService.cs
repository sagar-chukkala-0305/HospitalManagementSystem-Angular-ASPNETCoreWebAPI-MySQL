using HospitalManagement.BLL.Interfaces;
using HospitalManagement.DAL.Interfaces;
using HospitalManagement.DTO.Common;
using HospitalManagement.DTO.Laboratory;

namespace HospitalManagement.BLL.Services;

public sealed class LaboratoryService : ILaboratoryService
{
    private readonly ILaboratoryRepository _laboratoryRepository;

    public LaboratoryService(ILaboratoryRepository laboratoryRepository)
    {
        _laboratoryRepository = laboratoryRepository;
    }

    public Task<ApiResponse<LaboratoryListResponseDTO>> GetLaboratoriesAsync(
        LaboratoryListRequestDTO request,
        CancellationToken cancellationToken)
        => _laboratoryRepository.GetLaboratoriesAsync(request, cancellationToken);

    public Task<ApiResponse<LaboratoryDTO>> GetLaboratoryByIdAsync(
        long labId,
        long portalId,
        long facilityId,
        CancellationToken cancellationToken)
        => _laboratoryRepository.GetLaboratoryByIdAsync(
            labId, portalId, facilityId, cancellationToken);

    public Task<ApiResponse<LaboratoryOptionsDTO>> GetOptionsAsync(
        long portalId,
        long facilityId,
        CancellationToken cancellationToken)
        => _laboratoryRepository.GetOptionsAsync(portalId, facilityId, cancellationToken);

    public Task<ApiResponse<LaboratoryDTO>> CreateLaboratoryAsync(
        LaboratoryWriteRequestDTO request,
        CancellationToken cancellationToken)
        => _laboratoryRepository.CreateLaboratoryAsync(request, cancellationToken);

    public Task<ApiResponse<LaboratoryDTO>> UpdateLaboratoryAsync(
        long labId,
        LaboratoryWriteRequestDTO request,
        CancellationToken cancellationToken)
        => _laboratoryRepository.UpdateLaboratoryAsync(labId, request, cancellationToken);

    public Task<ApiResponse<LaboratoryDTO>> CancelLaboratoryAsync(
        long labId,
        long portalId,
        long facilityId,
        CancellationToken cancellationToken)
        => _laboratoryRepository.CancelLaboratoryAsync(
            labId, portalId, facilityId, cancellationToken);
}
