using HospitalManagement.BLL.Interfaces;
using HospitalManagement.DAL.Interfaces;
using HospitalManagement.DTO.Auth;

namespace HospitalManagement.BLL.Services;

public class FacilityService : IFacilityService
{
    private readonly IFacilityRepository _facilityRepository;

    public FacilityService(IFacilityRepository facilityRepository)
    {
        _facilityRepository = facilityRepository;
    }

    public Task<List<FacilityDTO>> GetFacilitiesAsync(
        long? userId,
        long? portalId,
        bool includeInactive,
        string? searchTerm,
        CancellationToken cancellationToken)
        => _facilityRepository.GetFacilitiesAsync(userId, portalId, includeInactive, searchTerm, cancellationToken);

    public Task<FacilityDTO?> GetFacilityByIdAsync(
        long facilityId,
        CancellationToken cancellationToken)
        => _facilityRepository.GetFacilityByIdAsync(facilityId, cancellationToken);

    public async Task<FacilityDTO> CreateFacilityAsync(
        CreateFacilityRequestDTO request,
        CancellationToken cancellationToken)
    {
        var facilityId = await _facilityRepository.CreateFacilityAsync(request, cancellationToken);
        return await _facilityRepository.GetFacilityByIdAsync(facilityId, cancellationToken)
            ?? throw new InvalidOperationException("The created facility could not be loaded.");
    }

    public Task<bool> UpdateFacilityAsync(
        long facilityId,
        UpdateFacilityRequestDTO request,
        CancellationToken cancellationToken)
        => _facilityRepository.UpdateFacilityAsync(facilityId, request, cancellationToken);

    public Task<bool> DeleteFacilityAsync(long facilityId, CancellationToken cancellationToken)
        => _facilityRepository.DeleteFacilityAsync(facilityId, cancellationToken);
}