using HospitalManagement.DTO.Auth;

namespace HospitalManagement.DAL.Interfaces;

public interface IPortalRepository
{
    Task<List<PortalDTO>> GetPortalsAsync(string? searchTerm, CancellationToken cancellationToken);
    Task<PortalDTO?> GetPortalByIdAsync(long portalId, CancellationToken cancellationToken);
    Task<long> CreatePortalAsync(CreatePortalRequestDTO request, CancellationToken cancellationToken);
    Task<bool> UpdatePortalAsync(long portalId, UpdatePortalRequestDTO request, CancellationToken cancellationToken);
    Task<bool> DeletePortalAsync(long portalId, CancellationToken cancellationToken);
}
