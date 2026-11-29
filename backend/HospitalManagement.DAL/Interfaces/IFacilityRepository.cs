using HospitalManagement.DTO.Auth;

namespace HospitalManagement.DAL.Interfaces;

public interface IFacilityRepository
{
    Task<List<FacilityDTO>> GetFacilitiesAsync(
        long? userId,
        long? portalId,
        bool includeInactive,
        string? searchTerm,
        CancellationToken cancellationToken);
    Task<FacilityDTO?> GetFacilityByIdAsync(long facilityId, CancellationToken cancellationToken);
    Task<long> CreateFacilityAsync(CreateFacilityRequestDTO request, CancellationToken cancellationToken);
    Task<bool> UpdateFacilityAsync(
        long facilityId,
        UpdateFacilityRequestDTO request,
        CancellationToken cancellationToken);
    Task<bool> DeleteFacilityAsync(long facilityId, CancellationToken cancellationToken);
}