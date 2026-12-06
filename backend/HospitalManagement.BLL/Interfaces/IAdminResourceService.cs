using HospitalManagement.DTO.Auth;

namespace HospitalManagement.BLL.Interfaces;

public interface IAdminResourceService
{
    Task<IReadOnlyList<AdminRecordDTO>> GetAllAsync(
        string resource,
        string? searchTerm,
        long? portalId,
        CancellationToken cancellationToken);
    Task<AdminRecordDTO?> GetByIdAsync(string resource, long id, CancellationToken cancellationToken);
    Task<AdminRecordDTO> CreateAsync(
        string resource,
        AdminRecordRequestDTO request,
        CancellationToken cancellationToken);
    Task<AdminRecordDTO?> UpdateAsync(
        string resource,
        long id,
        AdminRecordRequestDTO request,
        CancellationToken cancellationToken);
    Task<bool> DeleteAsync(string resource, long id, CancellationToken cancellationToken);
    Task<bool> RevokeSessionAsync(long sessionId, CancellationToken cancellationToken);
}
