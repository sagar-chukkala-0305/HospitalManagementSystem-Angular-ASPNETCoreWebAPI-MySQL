using HospitalManagement.BLL.Interfaces;
using HospitalManagement.DAL.Interfaces;
using HospitalManagement.DTO.Auth;

namespace HospitalManagement.BLL.Services;

public sealed class PortalResourceService : IPortalResourceService
{
    private readonly IPortalResourceRepository _repository;

    public PortalResourceService(IPortalResourceRepository repository)
    {
        _repository = repository;
    }

    public Task<IReadOnlyList<AdminRecordDTO>> GetAllAsync(
        string resource,
        long portalId,
        string? searchTerm,
        CancellationToken cancellationToken)
        => _repository.GetAllAsync(resource, portalId, searchTerm, cancellationToken);

    public Task<AdminRecordDTO?> GetByIdAsync(
        string resource,
        long portalId,
        long id,
        CancellationToken cancellationToken)
        => _repository.GetByIdAsync(resource, portalId, id, cancellationToken);

    public async Task<AdminRecordDTO> CreateAsync(
        string resource,
        long portalId,
        AdminRecordRequestDTO request,
        CancellationToken cancellationToken)
    {
        var id = await _repository.CreateAsync(resource, portalId, request, cancellationToken);
        return await _repository.GetByIdAsync(resource, portalId, id, cancellationToken)
            ?? throw new InvalidOperationException("The created portal record could not be loaded.");
    }

    public async Task<AdminRecordDTO?> UpdateAsync(
        string resource,
        long portalId,
        long id,
        AdminRecordRequestDTO request,
        CancellationToken cancellationToken)
    {
        if (!await _repository.UpdateAsync(resource, portalId, id, request, cancellationToken))
        {
            return null;
        }

        return await _repository.GetByIdAsync(resource, portalId, id, cancellationToken);
    }

    public Task<bool> DeleteAsync(
        string resource,
        long portalId,
        long id,
        CancellationToken cancellationToken)
        => _repository.DeleteAsync(resource, portalId, id, cancellationToken);
}
