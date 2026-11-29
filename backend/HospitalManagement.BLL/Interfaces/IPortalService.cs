using HospitalManagement.DTO.Auth;

namespace HospitalManagement.BLL.Interfaces;

public interface IPortalService
{
    Task<List<PortalDTO>> GetPortalsAsync(string? searchTerm, CancellationToken cancellationToken);
    Task<PortalDTO?> GetPortalByIdAsync(long portalId, CancellationToken cancellationToken);
    Task<PortalDTO> CreatePortalAsync(CreatePortalRequestDTO request, CancellationToken cancellationToken);
    Task<PortalDTO?> UpdatePortalAsync(long portalId, UpdatePortalRequestDTO request, CancellationToken cancellationToken);
    Task<bool> DeletePortalAsync(long portalId, CancellationToken cancellationToken);
}
