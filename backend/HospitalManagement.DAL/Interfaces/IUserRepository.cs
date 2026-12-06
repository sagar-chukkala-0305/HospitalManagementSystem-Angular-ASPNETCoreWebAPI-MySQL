using HospitalManagement.DTO.Auth;
using HospitalManagement.DAL.Models;

namespace HospitalManagement.DAL.Interfaces;

public interface IUserRepository
{
    Task<AdminUser?> GetUserByUsernameAsync(string username, CancellationToken cancellationToken);
    Task<UserSummaryDTO?> GetUserByIdAsync(long userId, CancellationToken cancellationToken);
    Task<List<PortalDTO>> GetUserPortalsAsync(long userId, CancellationToken cancellationToken);
    Task<List<string>> GetUserRoleNamesAsync(long userId, CancellationToken cancellationToken);
    Task<List<(long PortalId, long FacilityId, long PatientId)>> GetPatientAccountMappingsAsync(
        long userId,
        CancellationToken cancellationToken);
    Task<List<string>> GetAuthorizationPermissionsAsync(long userId, CancellationToken cancellationToken);
    Task<List<UserSummaryDTO>> GetUsersAsync(
        string? searchTerm,
        long? portalId,
        bool includeInactive,
        CancellationToken cancellationToken);
    Task<long> CreateUserAsync(CreateUserRequestDTO request, string passwordHash, CancellationToken cancellationToken);
    Task<bool> UpdateUserAsync(
        long userId,
        UpdateUserRequestDTO request,
        string? passwordHash,
        CancellationToken cancellationToken);
    Task<bool> DeleteUserAsync(long userId, CancellationToken cancellationToken);
    Task<bool> IsSuperAdminAsync(long userId, CancellationToken cancellationToken);
    Task<bool> HasProtectedAdminRoleAsync(long userId, CancellationToken cancellationToken);
    Task RecordAuthenticationAsync(long userId, CancellationToken cancellationToken);
    Task<bool> SelectFacilityAsync(long userId, SelectFacilityRequestDTO request, CancellationToken cancellationToken);
    Task<bool> UpdateSessionContextAsync(
        long userId,
        string tokenJti,
        SelectFacilityRequestDTO request,
        CancellationToken cancellationToken);
    Task<bool> IsActiveUserAsync(long userId, CancellationToken cancellationToken);
    Task RecordLoginAttemptAsync(long? userId, string username, string status, string? failureReason, CancellationToken cancellationToken);
    Task CreateSessionAsync(long userId, string tokenJti, DateTime expiresOn, string? ipAddress, string? userAgent, CancellationToken cancellationToken);
    Task<bool> RevokeSessionAsync(string tokenJti, CancellationToken cancellationToken);
    Task<bool> IsSessionActiveAsync(string tokenJti, CancellationToken cancellationToken);
}