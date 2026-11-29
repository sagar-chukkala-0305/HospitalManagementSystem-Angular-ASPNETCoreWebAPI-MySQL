using HospitalManagement.DTO.Common;
using HospitalManagement.DTO.Provider;

namespace HospitalManagement.DAL.Interfaces;

public interface IProviderRepository
{
    Task<List<ProviderDTO>> GetActiveProvidersAsync(
        long portalId,
        long facilityId,
        CancellationToken cancellationToken);

    Task<ApiResponse<PagedResult<ProviderDTO>>> GetProvidersAsync(
        ProviderListRequestDTO request,
        CancellationToken cancellationToken);

    Task<ApiResponse<ProviderDTO>> GetProviderByIdAsync(
        long providerId,
        long portalId,
        long facilityId,
        CancellationToken cancellationToken);

    Task<ApiResponse<ProviderDTO>> CreateProviderAsync(
        ProviderWriteRequestDTO request,
        CancellationToken cancellationToken);

    Task<ApiResponse<ProviderDTO>> UpdateProviderAsync(
        long providerId,
        ProviderWriteRequestDTO request,
        CancellationToken cancellationToken);

    Task<ApiResponse<ProviderDTO>> DeactivateProviderAsync(
        long providerId,
        long portalId,
        long facilityId,
        CancellationToken cancellationToken);
}
