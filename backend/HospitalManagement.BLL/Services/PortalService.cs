using HospitalManagement.BLL.Interfaces;
using HospitalManagement.DAL.Interfaces;
using HospitalManagement.DTO.Auth;

namespace HospitalManagement.BLL.Services;

public sealed class PortalService : IPortalService
{
    private readonly IPortalRepository _portalRepository;

    public PortalService(IPortalRepository portalRepository)
    {
        _portalRepository = portalRepository;
    }

    public Task<List<PortalDTO>> GetPortalsAsync(
        string? searchTerm,
        CancellationToken cancellationToken)
        => _portalRepository.GetPortalsAsync(searchTerm, cancellationToken);

    public Task<PortalDTO?> GetPortalByIdAsync(
        long portalId,
        CancellationToken cancellationToken)
        => _portalRepository.GetPortalByIdAsync(portalId, cancellationToken);

    public async Task<PortalDTO> CreatePortalAsync(
        CreatePortalRequestDTO request,
        CancellationToken cancellationToken)
    {
        var portalId = await _portalRepository.CreatePortalAsync(request, cancellationToken);
        return await _portalRepository.GetPortalByIdAsync(portalId, cancellationToken)
            ?? throw new InvalidOperationException("The created portal could not be loaded.");
    }

    public async Task<PortalDTO?> UpdatePortalAsync(
        long portalId,
        UpdatePortalRequestDTO request,
        CancellationToken cancellationToken)
    {
        return await _portalRepository.UpdatePortalAsync(portalId, request, cancellationToken)
            ? await _portalRepository.GetPortalByIdAsync(portalId, cancellationToken)
            : null;
    }

    public Task<bool> DeletePortalAsync(long portalId, CancellationToken cancellationToken)
        => _portalRepository.DeletePortalAsync(portalId, cancellationToken);
}
