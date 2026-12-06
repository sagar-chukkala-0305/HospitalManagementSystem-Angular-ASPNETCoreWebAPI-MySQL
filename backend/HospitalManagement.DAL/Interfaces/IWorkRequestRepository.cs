using HospitalManagement.DTO.Workflow;

namespace HospitalManagement.DAL.Interfaces;

public interface IWorkRequestRepository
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

    Task<long> CreateAsync(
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
