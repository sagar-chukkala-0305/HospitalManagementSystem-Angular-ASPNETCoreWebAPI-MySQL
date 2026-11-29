using HospitalManagement.DTO.Auth;

namespace HospitalManagement.BLL.Interfaces;

public interface IUserService
{
    Task<LoginResponseDTO?> LoginAsync(LoginRequestDTO request, CancellationToken cancellationToken);
    Task<UserSummaryDTO?> GetUserByIdAsync(long userId, CancellationToken cancellationToken);
    Task<List<PortalDTO>> GetUserPortalsAsync(long userId, CancellationToken cancellationToken);
    Task<List<string>> GetAuthorizationPermissionsAsync(long userId, CancellationToken cancellationToken);
    Task<List<UserSummaryDTO>> GetUsersAsync(string? searchTerm, CancellationToken cancellationToken);
    Task<UserSummaryDTO> CreateUserAsync(CreateUserRequestDTO request, CancellationToken cancellationToken);
    Task<bool> UpdateUserAsync(long userId, UpdateUserRequestDTO request, CancellationToken cancellationToken);
    Task<bool> DeleteUserAsync(long userId, CancellationToken cancellationToken);
    Task<bool> SelectFacilityAsync(long userId, SelectFacilityRequestDTO request, CancellationToken cancellationToken);
    Task<bool> IsActiveUserAsync(long userId, CancellationToken cancellationToken);
    Task CreateSessionAsync(long userId, string tokenJti, DateTime expiresOn, string? ipAddress, string? userAgent, CancellationToken cancellationToken);
    Task<bool> RevokeSessionAsync(string tokenJti, CancellationToken cancellationToken);
    Task<bool> IsSessionActiveAsync(string tokenJti, CancellationToken cancellationToken);
}