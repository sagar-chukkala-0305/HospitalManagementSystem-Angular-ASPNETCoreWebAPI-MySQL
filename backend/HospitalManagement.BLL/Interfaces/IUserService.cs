using HospitalManagement.DTO.Auth;

namespace HospitalManagement.BLL.Interfaces;

public interface IUserService
{
    Task<LoginResponseDTO?> LoginAsync(LoginRequestDTO request, CancellationToken cancellationToken);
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
    Task<UserSummaryDTO> CreateUserAsync(CreateUserRequestDTO request, CancellationToken cancellationToken);
    Task<bool> UpdateUserAsync(long userId, UpdateUserRequestDTO request, CancellationToken cancellationToken);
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
    Task CreateSessionAsync(long userId, string tokenJti, DateTime expiresOn, string? ipAddress, string? userAgent, CancellationToken cancellationToken);
    Task<bool> RevokeSessionAsync(string tokenJti, CancellationToken cancellationToken);
    Task<bool> IsSessionActiveAsync(string tokenJti, CancellationToken cancellationToken);
}