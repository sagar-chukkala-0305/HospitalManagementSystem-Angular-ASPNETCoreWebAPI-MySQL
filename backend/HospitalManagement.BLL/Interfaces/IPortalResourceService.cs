using HospitalManagement.DTO.Auth;

namespace HospitalManagement.BLL.Interfaces;

public interface IPortalResourceService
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
    Task<AdminRecordDTO> CreateAsync(
        string resource,
        long portalId,
        AdminRecordRequestDTO request,
        CancellationToken cancellationToken);
    Task<AdminRecordDTO?> UpdateAsync(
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
