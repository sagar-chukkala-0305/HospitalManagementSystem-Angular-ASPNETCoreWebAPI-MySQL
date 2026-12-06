using HospitalManagement.DTO.Workflow;

namespace HospitalManagement.BLL.Interfaces;

public interface IWorkRequestService
{
    Task<WorkRequestOptionsDTO> GetOptionsAsync(
        long portalId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<WorkRequestDTO>> GetAllAsync(
        string queue,
        long portalId,
        long facilityId,
        string? searchTerm,
        CancellationToken cancellationToken);

    Task<WorkRequestDTO> CreateAsync(
        string queue,
        CreateWorkRequestDTO request,
        long userId,
        CancellationToken cancellationToken);

    Task<WorkRequestDTO?> UpdateStatusAsync(
        string queue,
        long requestId,
        long portalId,
        long facilityId,
        string status,
        long userId,
        CancellationToken cancellationToken);
}
