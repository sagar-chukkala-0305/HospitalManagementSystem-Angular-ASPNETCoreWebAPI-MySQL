using HospitalManagement.BLL.Interfaces;
using HospitalManagement.DAL.Interfaces;
using HospitalManagement.DAL.Security;
using HospitalManagement.DTO.Auth;
using Microsoft.Extensions.Logging;

namespace HospitalManagement.BLL.Services;

public class UserService : IUserService
{
    private readonly IUserRepository _userRepository;
    private readonly ILogger<UserService> _logger;

    public UserService(IUserRepository userRepository, ILogger<UserService> logger)
    {
        _userRepository = userRepository;
        _logger = logger;
    }

    public async Task<LoginResponseDTO?> LoginAsync(
        LoginRequestDTO request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrWhiteSpace(request.Password))
        {
            return LoginFailure("Username and password are required.");
        }

        var username = request.Username.Trim();
        _logger.LogDebug("Looking up user for login.");
        var user = await _userRepository.GetUserByUsernameAsync(username, cancellationToken);
        if (user is null)
        {
            await _userRepository.RecordLoginAttemptAsync(
                null, username, "FAILED", "Invalid credentials", cancellationToken);
            return LoginFailure("Invalid username or password.");
        }

        if (!user.IsActive || user.IsLocked)
        {
            await _userRepository.RecordLoginAttemptAsync(
                user.UserId, username, "LOCKED", "Account is inactive or locked", cancellationToken);
            return LoginFailure("Invalid username or password.");
        }

        bool passwordIsValid;
        try
        {
            passwordIsValid = BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash);
        }
        catch (BCrypt.Net.SaltParseException exception)
        {
            _logger.LogWarning(exception, "Stored password hash for user ID {UserId} is invalid.", user.UserId);
            passwordIsValid = false;
        }
        catch (System.ArgumentException exception)
        {
            _logger.LogWarning(exception, "Stored password hash for user ID {UserId} is invalid.", user.UserId);
            passwordIsValid = false;
        }

        if (!passwordIsValid)
        {
            await _userRepository.RecordLoginAttemptAsync(
                user.UserId, username, "FAILED", "Invalid credentials", cancellationToken);
            return LoginFailure("Invalid username or password.");
        }

        var portals = await _userRepository.GetUserPortalsAsync(user.UserId, cancellationToken);
        await _userRepository.RecordLoginAttemptAsync(
            user.UserId, username, "SUCCESS", null, cancellationToken);
        await _userRepository.RecordAuthenticationAsync(user.UserId, cancellationToken);
        _logger.LogInformation("Login succeeded for user ID {UserId}.", user.UserId);

        return new LoginResponseDTO
        {
            Success = true,
            Message = "Login successful.",
            UserId = user.UserId,
            Username = user.Username,
            FirstName = user.FirstName,
            LastName = user.LastName,
            Email = user.Email,
            PortalId = user.PortalId,
            Portals = portals
        };
    }

    public Task<List<PortalDTO>> GetUserPortalsAsync(long userId, CancellationToken cancellationToken)
        => _userRepository.GetUserPortalsAsync(userId, cancellationToken);

    public Task<List<string>> GetUserRoleNamesAsync(long userId, CancellationToken cancellationToken)
        => _userRepository.GetUserRoleNamesAsync(userId, cancellationToken);

    public Task<List<(long PortalId, long FacilityId, long PatientId)>> GetPatientAccountMappingsAsync(
        long userId,
        CancellationToken cancellationToken)
        => _userRepository.GetPatientAccountMappingsAsync(userId, cancellationToken);

    public Task<List<string>> GetAuthorizationPermissionsAsync(
        long userId,
        CancellationToken cancellationToken)
        => _userRepository.GetAuthorizationPermissionsAsync(userId, cancellationToken);

    public Task<UserSummaryDTO?> GetUserByIdAsync(long userId, CancellationToken cancellationToken)
        => _userRepository.GetUserByIdAsync(userId, cancellationToken);

    public Task<List<UserSummaryDTO>> GetUsersAsync(
        string? searchTerm,
        long? portalId,
        bool includeInactive,
        CancellationToken cancellationToken)
        => _userRepository.GetUsersAsync(searchTerm, portalId, includeInactive, cancellationToken);

    public async Task<UserSummaryDTO> CreateUserAsync(
        CreateUserRequestDTO request,
        CancellationToken cancellationToken)
    {
        var passwordHash = BcryptHasher.HashPassword(request.Password);
        var userId = await _userRepository.CreateUserAsync(request, passwordHash, cancellationToken);

        return new UserSummaryDTO
        {
            UserId = userId,
            Username = request.Username.Trim(),
            Email = request.Email.Trim(),
            FirstName = request.FirstName.Trim(),
            LastName = request.LastName.Trim(),
            Phone = request.Phone?.Trim() ?? string.Empty,
            PortalId = request.PortalId,
            IsActive = true,
            IsLocked = false
        };
    }

    public Task<bool> UpdateUserAsync(
        long userId,
        UpdateUserRequestDTO request,
        CancellationToken cancellationToken)
    {
        var passwordHash = string.IsNullOrWhiteSpace(request.Password)
            ? null
            : BcryptHasher.HashPassword(request.Password);
        return _userRepository.UpdateUserAsync(userId, request, passwordHash, cancellationToken);
    }

    public Task<bool> DeleteUserAsync(long userId, CancellationToken cancellationToken)
        => _userRepository.DeleteUserAsync(userId, cancellationToken);

    public Task<bool> IsSuperAdminAsync(long userId, CancellationToken cancellationToken)
        => _userRepository.IsSuperAdminAsync(userId, cancellationToken);

    public Task<bool> HasProtectedAdminRoleAsync(long userId, CancellationToken cancellationToken)
        => _userRepository.HasProtectedAdminRoleAsync(userId, cancellationToken);

    public Task RecordAuthenticationAsync(long userId, CancellationToken cancellationToken)
        => _userRepository.RecordAuthenticationAsync(userId, cancellationToken);

    public Task<bool> SelectFacilityAsync(
        long userId,
        SelectFacilityRequestDTO request,
        CancellationToken cancellationToken)
        => _userRepository.SelectFacilityAsync(userId, request, cancellationToken);

    public Task<bool> UpdateSessionContextAsync(
        long userId,
        string tokenJti,
        SelectFacilityRequestDTO request,
        CancellationToken cancellationToken)
        => _userRepository.UpdateSessionContextAsync(userId, tokenJti, request, cancellationToken);

    public Task<bool> IsActiveUserAsync(long userId, CancellationToken cancellationToken)
        => _userRepository.IsActiveUserAsync(userId, cancellationToken);

    public Task CreateSessionAsync(
        long userId,
        string tokenJti,
        DateTime expiresOn,
        string? ipAddress,
        string? userAgent,
        CancellationToken cancellationToken)
        => _userRepository.CreateSessionAsync(
            userId, tokenJti, expiresOn, ipAddress, userAgent, cancellationToken);

    public Task<bool> RevokeSessionAsync(string tokenJti, CancellationToken cancellationToken)
        => _userRepository.RevokeSessionAsync(tokenJti, cancellationToken);

    public Task<bool> IsSessionActiveAsync(string tokenJti, CancellationToken cancellationToken)
        => _userRepository.IsSessionActiveAsync(tokenJti, cancellationToken);

    private static LoginResponseDTO LoginFailure(string message)
        => new()
        {
            Success = false,
            Message = message
        };
}