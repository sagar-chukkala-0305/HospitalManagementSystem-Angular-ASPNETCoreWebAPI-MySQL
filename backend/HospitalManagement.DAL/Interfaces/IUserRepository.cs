using HospitalManagement.DTO.Auth;
using HospitalManagement.DAL.Models;

namespace HospitalManagement.DAL.Interfaces;

public interface IUserRepository
{
    Task<AdminUser?> GetUserByUsernameAsync(string username, CancellationToken cancellationToken);
    Task<UserSummaryDTO?> GetUserByIdAsync(long userId, CancellationToken cancellationToken);
    Task<List<PortalDTO>> GetUserPortalsAsync(long userId, CancellationToken cancellationToken);
    Task<List<string>> GetAuthorizationPermissionsAsync(long userId, CancellationToken cancellationToken);
    Task<List<UserSummaryDTO>> GetUsersAsync(string? searchTerm, CancellationToken cancellationToken);
    Task<long> CreateUserAsync(CreateUserRequestDTO request, string passwordHash, CancellationToken cancellationToken);
    Task<bool> UpdateUserAsync(long userId, UpdateUserRequestDTO request, CancellationToken cancellationToken);
    Task<bool> DeleteUserAsync(long userId, CancellationToken cancellationToken);
    Task<bool> SelectFacilityAsync(long userId, SelectFacilityRequestDTO request, CancellationToken cancellationToken);
    Task<bool> IsActiveUserAsync(long userId, CancellationToken cancellationToken);
    Task RecordLoginAttemptAsync(long? userId, string username, string status, string? failureReason, CancellationToken cancellationToken);
    Task CreateSessionAsync(long userId, string tokenJti, DateTime expiresOn, string? ipAddress, string? userAgent, CancellationToken cancellationToken);
    Task<bool> RevokeSessionAsync(string tokenJti, CancellationToken cancellationToken);
    Task<bool> IsSessionActiveAsync(string tokenJti, CancellationToken cancellationToken);
}