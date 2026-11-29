using HospitalManagement.DTO.Auth;

namespace HospitalManagement.DAL.Interfaces;

public interface IPortalResourceRepository
{
    Task<IReadOnlyList<AdminRecordDTO>> GetAllAsync(
        string resource,
        long portalId,
        string? searchTerm,
        CancellationToken cancellationToken);
    Task<AdminRecordDTO?> GetByIdAsync(
        string resource,
        long portalId,
        long id,
        CancellationToken cancellationToken);
    Task<long> CreateAsync(
        string resource,
        long portalId,
        AdminRecordRequestDTO request,
        CancellationToken cancellationToken);
    Task<bool> UpdateAsync(
        string resource,
        long portalId,
        long id,
        AdminRecordRequestDTO request,
        CancellationToken cancellationToken);
    Task<bool> DeleteAsync(
        string resource,
        long portalId,
        long id,
        CancellationToken cancellationToken);
}
