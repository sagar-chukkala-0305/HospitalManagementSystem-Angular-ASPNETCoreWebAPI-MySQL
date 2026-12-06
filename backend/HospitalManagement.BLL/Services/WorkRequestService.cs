using HospitalManagement.BLL.Interfaces;
using HospitalManagement.DAL.Interfaces;
using HospitalManagement.DTO.Workflow;

namespace HospitalManagement.BLL.Services;

public sealed class WorkRequestService : IWorkRequestService
{
    private static readonly HashSet<string> SupportedQueues =
        new(StringComparer.OrdinalIgnoreCase) { "pharmacy", "laboratory" };

    private readonly IWorkRequestRepository _repository;

    public WorkRequestService(IWorkRequestRepository repository)
    {
        _repository = repository;
    }

    public Task<WorkRequestOptionsDTO> GetOptionsAsync(
        long portalId,
        CancellationToken cancellationToken)
        => _repository.GetOptionsAsync(portalId, cancellationToken);

    public Task<IReadOnlyList<WorkRequestDTO>> GetAllAsync(
        string queue,
        long portalId,
        long facilityId,
        string? searchTerm,
        CancellationToken cancellationToken)
    {
        EnsureQueue(queue);
        return _repository.GetAllAsync(queue, portalId, facilityId, searchTerm, cancellationToken);
    }

    public async Task<WorkRequestDTO> CreateAsync(
        string queue,
        CreateWorkRequestDTO request,
        long userId,
        CancellationToken cancellationToken)
    {
        EnsureQueue(queue);
        if (string.IsNullOrWhiteSpace(request.RequestName))
        {
            throw new ArgumentException("A request name is required.", nameof(request));
        }

        var id = await _repository.CreateAsync(queue, request, userId, cancellationToken);
        var records = await _repository.GetAllAsync(
            queue, request.PortalId, request.FacilityId, null, cancellationToken);
        return records.FirstOrDefault(record => record.RequestId == id)
            ?? throw new InvalidOperationException("The created request could not be loaded.");
    }

    public Task<WorkRequestDTO?> UpdateStatusAsync(
        string queue,
        long requestId,
        long portalId,
        long facilityId,
        string status,
        long userId,
        CancellationToken cancellationToken)
    {
        EnsureQueue(queue);
        var normalizedStatus = status.Trim().ToLowerInvariant();
        if (normalizedStatus is not ("approved" or "rejected" or "completed"))
        {
            throw new ArgumentException("Status must be Approved, Rejected, or Completed.", nameof(status));
        }

        return _repository.UpdateStatusAsync(
            queue, requestId, portalId, facilityId, normalizedStatus, userId, cancellationToken);
    }

    private static void EnsureQueue(string queue)
    {
        if (!SupportedQueues.Contains(queue))
        {
            throw new ArgumentException("The requested work queue is not supported.", nameof(queue));
        }
    }
}
