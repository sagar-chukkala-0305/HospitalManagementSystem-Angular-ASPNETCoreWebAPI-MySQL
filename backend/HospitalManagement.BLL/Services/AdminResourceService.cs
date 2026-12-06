using HospitalManagement.BLL.Interfaces;
using HospitalManagement.DAL.Interfaces;
using HospitalManagement.DTO.Auth;

namespace HospitalManagement.BLL.Services;

public sealed class AdminResourceService : IAdminResourceService
{
    private readonly IAdminResourceRepository _repository;

    public AdminResourceService(IAdminResourceRepository repository)
    {
        _repository = repository;
    }

    public Task<IReadOnlyList<AdminRecordDTO>> GetAllAsync(
        string resource,
        string? searchTerm,
        long? portalId,
        CancellationToken cancellationToken)
        => _repository.GetAllAsync(resource, searchTerm, portalId, cancellationToken);

    public Task<AdminRecordDTO?> GetByIdAsync(
        string resource,
        long id,
        CancellationToken cancellationToken)
        => _repository.GetByIdAsync(resource, id, cancellationToken);

    public async Task<AdminRecordDTO> CreateAsync(
        string resource,
        AdminRecordRequestDTO request,
        CancellationToken cancellationToken)
    {
        var id = await _repository.CreateAsync(resource, request, cancellationToken);
        return await _repository.GetByIdAsync(resource, id, cancellationToken)
            ?? throw new InvalidOperationException("The created record could not be loaded.");
    }

    public async Task<AdminRecordDTO?> UpdateAsync(
        string resource,
        long id,
        AdminRecordRequestDTO request,
        CancellationToken cancellationToken)
    {
        if (!await _repository.UpdateAsync(resource, id, request, cancellationToken))
        {
            return null;
        }

        return await _repository.GetByIdAsync(resource, id, cancellationToken);
    }

    public Task<bool> DeleteAsync(string resource, long id, CancellationToken cancellationToken)
        => _repository.DeleteAsync(resource, id, cancellationToken);

    public Task<bool> RevokeSessionAsync(long sessionId, CancellationToken cancellationToken)
        => _repository.RevokeSessionAsync(sessionId, cancellationToken);
}
