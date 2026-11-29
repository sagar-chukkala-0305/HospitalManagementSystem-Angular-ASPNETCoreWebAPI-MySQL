using HospitalManagement.DTO.Auth;

namespace HospitalManagement.BLL.Interfaces;

public interface IFacilityService
{
    Task<List<FacilityDTO>> GetFacilitiesAsync(
        long? userId,
        long? portalId,
        bool includeInactive,
        string? searchTerm,
        CancellationToken cancellationToken);
    Task<FacilityDTO?> GetFacilityByIdAsync(long facilityId, CancellationToken cancellationToken);
    Task<FacilityDTO> CreateFacilityAsync(CreateFacilityRequestDTO request, CancellationToken cancellationToken);
    Task<bool> UpdateFacilityAsync(
        long facilityId,
        UpdateFacilityRequestDTO request,
        CancellationToken cancellationToken);
    Task<bool> DeleteFacilityAsync(long facilityId, CancellationToken cancellationToken);
}