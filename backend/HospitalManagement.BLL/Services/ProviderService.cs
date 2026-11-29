using HospitalManagement.BLL.Interfaces;
using HospitalManagement.DAL.Interfaces;
using HospitalManagement.DTO.Common;
using HospitalManagement.DTO.Provider;

namespace HospitalManagement.BLL.Services;

public sealed class ProviderService : IProviderService
{
    private readonly IProviderRepository _providerRepository;

    public ProviderService(IProviderRepository providerRepository)
    {
        _providerRepository = providerRepository;
    }

    public Task<List<ProviderDTO>> GetActiveProvidersAsync(
        long portalId,
        long facilityId,
        CancellationToken cancellationToken)
        => _providerRepository.GetActiveProvidersAsync(portalId, facilityId, cancellationToken);

    public Task<ApiResponse<PagedResult<ProviderDTO>>> GetProvidersAsync(
        ProviderListRequestDTO request,
        CancellationToken cancellationToken)
        => _providerRepository.GetProvidersAsync(request, cancellationToken);

    public Task<ApiResponse<ProviderDTO>> GetProviderByIdAsync(
        long providerId,
        long portalId,
        long facilityId,
        CancellationToken cancellationToken)
        => _providerRepository.GetProviderByIdAsync(
            providerId, portalId, facilityId, cancellationToken);

    public Task<ApiResponse<ProviderDTO>> CreateProviderAsync(
        ProviderWriteRequestDTO request,
        CancellationToken cancellationToken)
        => _providerRepository.CreateProviderAsync(request, cancellationToken);

    public Task<ApiResponse<ProviderDTO>> UpdateProviderAsync(
        long providerId,
        ProviderWriteRequestDTO request,
        CancellationToken cancellationToken)
        => _providerRepository.UpdateProviderAsync(providerId, request, cancellationToken);

    public Task<ApiResponse<ProviderDTO>> DeactivateProviderAsync(
        long providerId,
        long portalId,
        long facilityId,
        CancellationToken cancellationToken)
        => _providerRepository.DeactivateProviderAsync(
            providerId, portalId, facilityId, cancellationToken);
}
