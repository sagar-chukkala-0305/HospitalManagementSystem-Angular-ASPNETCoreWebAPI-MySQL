using System.Data.Common;
using HospitalManagement.DAL.Database;
using HospitalManagement.DAL.Interfaces;
using HospitalManagement.DAL.Models;
using HospitalManagement.DTO.Auth;
using Microsoft.Extensions.Logging;
using MySql.Data.MySqlClient;

namespace HospitalManagement.DAL.Repositories;

public sealed class UserRepository : IUserRepository
{
    private readonly AdminDbContext _database;
    private readonly ILogger<UserRepository> _logger;

    public UserRepository(AdminDbContext database, ILogger<UserRepository> logger)
    {
        _database = database;
        _logger = logger;
    }

    public async Task<AdminUser?> GetUserByUsernameAsync(
        string username,
        CancellationToken cancellationToken)
    {
        using var connection = await _database.OpenConnectionAsync(cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT user_id, username, password_hash, email, first_name, last_name,
                   phone, portal_id, is_active, is_locked
            FROM users
            WHERE username = @username
            LIMIT 1;
            """;
        command.Parameters.AddWithValue("@username", username);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return null;
        }

        return new AdminUser
        {
            UserId = ReadInt64(reader, "user_id"),
            Username = ReadString(reader, "username"),
            PasswordHash = ReadString(reader, "password_hash"),
            Email = ReadString(reader, "email"),
            FirstName = ReadString(reader, "first_name"),
            LastName = ReadString(reader, "last_name"),
            Phone = IsNull(reader, "phone") ? string.Empty : ReadString(reader, "phone"),
            PortalId = IsNull(reader, "portal_id") ? null : ReadInt64(reader, "portal_id"),
            IsActive = ReadBoolean(reader, "is_active"),
            IsLocked = ReadBoolean(reader, "is_locked")
        };
    }

    public async Task<List<PortalDTO>> GetUserPortalsAsync(
        long userId,
        CancellationToken cancellationToken)
    {
        using var connection = await _database.OpenConnectionAsync(cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT DISTINCT p.portal_id, p.portal_name, p.portal_alias, p.is_active
            FROM users u
            CROSS JOIN portals p
            LEFT JOIN userroles ur
                ON ur.user_id = @userId
                AND (ur.portal_id = p.portal_id OR ur.portal_id IS NULL)
            LEFT JOIN roles r
                ON r.role_id = ur.role_id
                AND r.is_active = 1
            LEFT JOIN facilities f
                ON f.portal_id = p.portal_id
                AND f.is_active = 1
            LEFT JOIN userfacilities uf
                ON uf.facility_id = f.facility_id
                AND uf.user_id = @userId
                AND uf.is_active = 1
            WHERE u.user_id = @userId
              AND p.is_active = 1
              AND (
                    (u.portal_id = 0 AND EXISTS (
                        SELECT 1
                        FROM userroles super_ur
                        INNER JOIN roles super_role
                            ON super_role.role_id = super_ur.role_id
                            AND super_role.is_active = 1
                        WHERE super_ur.user_id = u.user_id
                          AND LOWER(super_role.role_name) = 'super admin'
                    ))
                    OR u.portal_id = p.portal_id
                    OR u.portal_id IS NULL
              )
              AND (
                    (u.portal_id = 0 AND EXISTS (
                        SELECT 1
                        FROM userroles super_ur
                        INNER JOIN roles super_role
                            ON super_role.role_id = super_ur.role_id
                            AND super_role.is_active = 1
                        WHERE super_ur.user_id = u.user_id
                          AND LOWER(super_role.role_name) = 'super admin'
                    ))
                    OR LOWER(COALESCE(r.role_name, '')) = 'super admin'
                    OR r.role_id IS NOT NULL
                    OR uf.user_facility_id IS NOT NULL
              )
            ORDER BY p.portal_name;
            """;
        command.Parameters.AddWithValue("@userId", userId);

        var portals = new List<PortalDTO>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            portals.Add(new PortalDTO
            {
                PortalId = ReadInt64(reader, "portal_id"),
                PortalName = ReadString(reader, "portal_name"),
                PortalAlias = ReadString(reader, "portal_alias"),
                IsActive = ReadBoolean(reader, "is_active")
            });
        }

        return portals;
    }

    public async Task<List<string>> GetUserRoleNamesAsync(
        long userId,
        CancellationToken cancellationToken)
    {
        using var connection = await _database.OpenConnectionAsync(cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT DISTINCT r.role_name
            FROM userroles ur
            INNER JOIN roles r ON r.role_id = ur.role_id AND r.is_active = 1
            WHERE ur.user_id = @userId;
            """;
        command.Parameters.AddWithValue("@userId", userId);

        var roles = new List<string>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            roles.Add(reader.GetString(0));
        }

        return roles;
    }

    public async Task<List<(long PortalId, long FacilityId, long PatientId)>> GetPatientAccountMappingsAsync(
        long userId,
        CancellationToken cancellationToken)
    {
        using var connection = await _database.OpenConnectionAsync(cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT portal_id, facility_id, patient_id
            FROM patient_accounts
            WHERE user_id = @userId
            ORDER BY portal_id;
            """;
        command.Parameters.AddWithValue("@userId", userId);

        var mappings = new List<(long PortalId, long FacilityId, long PatientId)>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            mappings.Add((reader.GetInt64(0), reader.GetInt64(1), reader.GetInt64(2)));
        }

        return mappings;
    }

    public async Task<List<string>> GetAuthorizationPermissionsAsync(
        long userId,
        CancellationToken cancellationToken)
    {
        using var connection = await _database.OpenConnectionAsync(cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT DISTINCT COALESCE(ur.portal_id, f.portal_id) AS scope_portal_id,
                   LOWER(r.role_name) AS role_name,
                   ur.facility_id, LOWER(t.tab_key) AS tab_key,
                   a.can_view, a.can_create, a.can_update, a.can_delete, a.can_export
            FROM userroles ur
            INNER JOIN roles r ON r.role_id = ur.role_id AND r.is_active = 1
            INNER JOIN authorization a ON a.role_id = ur.role_id
            INNER JOIN tabs t ON t.tab_id = a.tab_id AND t.is_active = 1
            LEFT JOIN facilities f ON f.facility_id = ur.facility_id
            WHERE ur.user_id = @userId;
            """;
        command.Parameters.AddWithValue("@userId", userId);

        var permissions = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var tabKey = reader.GetString(reader.GetOrdinal("tab_key"));
            var portalIdOrdinal = reader.GetOrdinal("scope_portal_id");
            var facilityIdOrdinal = reader.GetOrdinal("facility_id");
            var roleName = reader.GetString(reader.GetOrdinal("role_name"));
            var scope = string.Equals(roleName, "super admin", StringComparison.OrdinalIgnoreCase)
                || (IsNull(reader, "scope_portal_id") && IsNull(reader, "facility_id"))
                ? "global"
                : reader.IsDBNull(portalIdOrdinal)
                && reader.IsDBNull(facilityIdOrdinal)
                ? "global"
                : $"portal:{reader.GetInt64(portalIdOrdinal)}";
            foreach (var (column, action) in new[]
            {
                ("can_view", "view"),
                ("can_create", "create"),
                ("can_update", "update"),
                ("can_delete", "delete"),
                ("can_export", "export")
            })
            {
                if (ReadBoolean(reader, column))
                {
                    permissions.Add($"{scope}:{tabKey}:{action}");
                }
            }
        }

        return permissions.ToList();
    }

    public async Task<List<UserSummaryDTO>> GetUsersAsync(
        string? searchTerm,
        long? portalId,
        bool includeInactive,
        CancellationToken cancellationToken)
    {
        using var connection = await _database.OpenConnectionAsync(cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT u.user_id, u.username, u.email, u.first_name, u.last_name, u.phone,
                   u.portal_id,
                   CASE WHEN u.portal_id = 0 THEN 'All portals (Super Admin)' ELSE p.portal_name END AS portal_name,
                   u.is_active, u.is_locked
            FROM users u
            LEFT JOIN portals p ON p.portal_id = u.portal_id
            WHERE (@includeInactive = 1 OR u.is_active = 1)
              AND (@portalId IS NULL OR u.portal_id IN (@portalId, 0))
              AND (@searchTerm IS NULL
                   OR u.username LIKE CONCAT('%', @searchTerm, '%')
                   OR u.email LIKE CONCAT('%', @searchTerm, '%')
                   OR u.first_name LIKE CONCAT('%', @searchTerm, '%')
                   OR u.last_name LIKE CONCAT('%', @searchTerm, '%')
                   OR p.portal_name LIKE CONCAT('%', @searchTerm, '%'))
            ORDER BY u.last_name, u.first_name, u.user_id;
            """;
        command.Parameters.AddWithValue(
            "@searchTerm",
            string.IsNullOrWhiteSpace(searchTerm) ? DBNull.Value : searchTerm.Trim());
        command.Parameters.AddWithValue("@includeInactive", includeInactive);
        command.Parameters.AddWithValue("@portalId", portalId.HasValue ? portalId.Value : DBNull.Value);

        var users = new List<UserSummaryDTO>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            users.Add(ReadUserSummary(reader));
        }

        return users;
    }

    public async Task<UserSummaryDTO?> GetUserByIdAsync(
        long userId,
        CancellationToken cancellationToken)
    {
        using var connection = await _database.OpenConnectionAsync(cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT u.user_id, u.username, u.email, u.first_name, u.last_name, u.phone,
                   u.portal_id,
                   CASE WHEN u.portal_id = 0 THEN 'All portals (Super Admin)' ELSE p.portal_name END AS portal_name,
                   u.is_active, u.is_locked
            FROM users u
            LEFT JOIN portals p ON p.portal_id = u.portal_id
            WHERE u.user_id = @userId
            LIMIT 1;
            """;
        command.Parameters.AddWithValue("@userId", userId);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? ReadUserSummary(reader) : null;
    }

    public async Task<long> CreateUserAsync(
        CreateUserRequestDTO request,
        string passwordHash,
        CancellationToken cancellationToken)
    {
        using var connection = await _database.OpenConnectionAsync(cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO users
                (username, email, password_hash, first_name, last_name, phone, portal_id)
            VALUES
                (@username, @email, @passwordHash, @firstName, @lastName, @phone, @portalId);
            """;
        command.Parameters.AddWithValue("@username", request.Username.Trim());
        command.Parameters.AddWithValue("@email", request.Email.Trim());
        command.Parameters.AddWithValue("@passwordHash", passwordHash);
        command.Parameters.AddWithValue("@firstName", request.FirstName.Trim());
        command.Parameters.AddWithValue("@lastName", request.LastName.Trim());
        command.Parameters.AddWithValue("@phone", request.Phone is null ? DBNull.Value : request.Phone.Trim());
        command.Parameters.AddWithValue("@portalId", request.PortalId);
        await command.ExecuteNonQueryAsync(cancellationToken);
        return command.LastInsertedId;
    }

    public async Task<bool> UpdateUserAsync(
        long userId,
        UpdateUserRequestDTO request,
        string? passwordHash,
        CancellationToken cancellationToken)
    {
        using var connection = await _database.OpenConnectionAsync(cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE users
            SET username = @username,
                email = @email,
                first_name = @firstName,
                last_name = @lastName,
                phone = @phone,
                portal_id = @portalId,
                is_active = @isActive,
                is_locked = @isLocked,
                updated_on = CURRENT_TIMESTAMP
            """ + (passwordHash is null ? string.Empty : ", password_hash = @passwordHash") + """
            WHERE user_id = @userId;
            """;
        command.Parameters.AddWithValue("@userId", userId);
        command.Parameters.AddWithValue("@username", request.Username.Trim());
        command.Parameters.AddWithValue("@email", request.Email.Trim());
        command.Parameters.AddWithValue("@firstName", request.FirstName.Trim());
        command.Parameters.AddWithValue("@lastName", request.LastName.Trim());
        command.Parameters.AddWithValue("@phone", request.Phone is null ? DBNull.Value : request.Phone.Trim());
        command.Parameters.AddWithValue("@portalId", request.PortalId);
        command.Parameters.AddWithValue("@isActive", request.IsActive);
        command.Parameters.AddWithValue("@isLocked", request.IsLocked);
        if (passwordHash is not null)
        {
            command.Parameters.AddWithValue("@passwordHash", passwordHash);
        }
        var affectedRows = await command.ExecuteNonQueryAsync(cancellationToken);
        return affectedRows > 0 || await UserExistsAsync(connection, userId, cancellationToken);
    }

    public async Task<bool> IsSuperAdminAsync(long userId, CancellationToken cancellationToken)
    {
        using var connection = await _database.OpenConnectionAsync(cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT EXISTS(
                SELECT 1
                FROM userroles ur
                INNER JOIN roles r ON r.role_id = ur.role_id
                WHERE ur.user_id = @userId
                  AND r.is_active = 1
                  AND LOWER(r.role_name) = 'super admin'
            );
            """;
        command.Parameters.AddWithValue("@userId", userId);
        return Convert.ToBoolean(await command.ExecuteScalarAsync(cancellationToken));
    }

    public async Task<bool> HasProtectedAdminRoleAsync(long userId, CancellationToken cancellationToken)
    {
        using var connection = await _database.OpenConnectionAsync(cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT EXISTS(
                SELECT 1
                FROM userroles ur
                INNER JOIN roles r ON r.role_id = ur.role_id
                WHERE ur.user_id = @userId
                  AND r.is_active = 1
                  AND LOWER(r.role_name) IN ('admin', 'super admin')
            );
            """;
        command.Parameters.AddWithValue("@userId", userId);
        return Convert.ToBoolean(await command.ExecuteScalarAsync(cancellationToken));
    }

    public async Task RecordAuthenticationAsync(long userId, CancellationToken cancellationToken)
    {
        using var connection = await _database.OpenConnectionAsync(cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO authentication (user_id, auth_type, expires_on, verified_on, created_on)
            VALUES (@userId, 'PASSWORD_LOGIN', NULL, CURRENT_TIMESTAMP, CURRENT_TIMESTAMP);
            """;
        command.Parameters.AddWithValue("@userId", userId);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<bool> DeleteUserAsync(long userId, CancellationToken cancellationToken)
    {
        using var connection = await _database.OpenConnectionAsync(cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE users
            SET is_active = 0,
                is_locked = 1,
                updated_on = CURRENT_TIMESTAMP
            WHERE user_id = @userId;
            """;
        command.Parameters.AddWithValue("@userId", userId);
        var affectedRows = await command.ExecuteNonQueryAsync(cancellationToken);
        return affectedRows > 0 || await UserExistsAsync(connection, userId, cancellationToken);
    }

    public async Task<bool> SelectFacilityAsync(
        long userId,
        SelectFacilityRequestDTO request,
        CancellationToken cancellationToken)
    {
        using var connection = await _database.OpenConnectionAsync(cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT 1
            FROM facilities f
            WHERE f.facility_id = @facilityId
              AND f.portal_id = @portalId
              AND f.is_active = 1
              AND EXISTS (
                  SELECT 1 FROM users u
                  WHERE u.user_id = @userId AND u.is_active = 1 AND u.is_locked = 0
              )
            LIMIT 1;
            """;
        command.Parameters.AddWithValue("@userId", userId);
        command.Parameters.AddWithValue("@facilityId", request.FacilityId);
        command.Parameters.AddWithValue("@portalId", request.PortalId);
        return await command.ExecuteScalarAsync(cancellationToken) is not null;
    }

    public async Task<bool> UpdateSessionContextAsync(
        long userId,
        string tokenJti,
        SelectFacilityRequestDTO request,
        CancellationToken cancellationToken)
    {
        using var connection = await _database.OpenConnectionAsync(cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE sessions
            SET portal_id = @portalId,
                facility_id = @facilityId
            WHERE user_id = @userId
              AND token_jti = @tokenJti
              AND revoked_on IS NULL
              AND expires_on > CURRENT_TIMESTAMP;
            """;
        command.Parameters.AddWithValue("@portalId", request.PortalId);
        command.Parameters.AddWithValue("@facilityId", request.FacilityId);
        command.Parameters.AddWithValue("@userId", userId);
        command.Parameters.AddWithValue("@tokenJti", tokenJti);
        if (await command.ExecuteNonQueryAsync(cancellationToken) > 0) return true;

        using var verifyCommand = connection.CreateCommand();
        verifyCommand.CommandText = """
            SELECT EXISTS(
                SELECT 1
                FROM sessions
                WHERE user_id = @userId
                  AND token_jti = @tokenJti
                  AND portal_id = @portalId
                  AND facility_id = @facilityId
                  AND revoked_on IS NULL
                  AND expires_on > CURRENT_TIMESTAMP
            );
            """;
        verifyCommand.Parameters.AddWithValue("@portalId", request.PortalId);
        verifyCommand.Parameters.AddWithValue("@facilityId", request.FacilityId);
        verifyCommand.Parameters.AddWithValue("@userId", userId);
        verifyCommand.Parameters.AddWithValue("@tokenJti", tokenJti);
        return Convert.ToBoolean(await verifyCommand.ExecuteScalarAsync(cancellationToken));
    }

    public async Task<bool> IsActiveUserAsync(long userId, CancellationToken cancellationToken)
    {
        using var connection = await _database.OpenConnectionAsync(cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT is_active = 1 AND is_locked = 0
            FROM users
            WHERE user_id = @userId
            LIMIT 1;
            """;
        command.Parameters.AddWithValue("@userId", userId);
        var result = await command.ExecuteScalarAsync(cancellationToken);
        return result is not null && Convert.ToBoolean(result);
    }

    public async Task RecordLoginAttemptAsync(
        long? userId,
        string username,
        string status,
        string? failureReason,
        CancellationToken cancellationToken)
    {
        if (status is not ("SUCCESS" or "FAILED" or "LOCKED" or "LOGOUT"))
        {
            throw new ArgumentOutOfRangeException(nameof(status), "Unsupported login status.");
        }

        using var connection = await _database.OpenConnectionAsync(cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO userlogintracking (user_id, username_entered, login_status, failure_reason)
            VALUES (@userId, @username, @status, @failureReason);
            """;
        command.Parameters.AddWithValue("@userId", userId.HasValue ? userId.Value : DBNull.Value);
        command.Parameters.AddWithValue("@username", username);
        command.Parameters.AddWithValue("@status", status);
        command.Parameters.AddWithValue("@failureReason", failureReason is null ? DBNull.Value : failureReason);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task CreateSessionAsync(
        long userId,
        string tokenJti,
        DateTime expiresOn,
        string? ipAddress,
        string? userAgent,
        CancellationToken cancellationToken)
    {
        using var connection = await _database.OpenConnectionAsync(cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO sessions (user_id, token_jti, expires_on, ip_address, user_agent)
            VALUES (@userId, @tokenJti, @expiresOn, @ipAddress, @userAgent);
            """;
        command.Parameters.AddWithValue("@userId", userId);
        command.Parameters.AddWithValue("@tokenJti", tokenJti);
        command.Parameters.AddWithValue("@expiresOn", expiresOn);
        command.Parameters.AddWithValue("@ipAddress", ipAddress is null ? DBNull.Value : ipAddress);
        command.Parameters.AddWithValue("@userAgent", userAgent is null ? DBNull.Value : userAgent);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task<bool> RevokeSessionAsync(string tokenJti, CancellationToken cancellationToken)
    {
        using var connection = await _database.OpenConnectionAsync(cancellationToken);
        using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        using var findCommand = connection.CreateCommand();
        findCommand.Transaction = transaction;
        findCommand.CommandText = """
            SELECT user_id
            FROM sessions
            WHERE token_jti = @tokenJti AND revoked_on IS NULL
            LIMIT 1;
            """;
        findCommand.Parameters.AddWithValue("@tokenJti", tokenJti);
        var userId = await findCommand.ExecuteScalarAsync(cancellationToken);
        if (userId is null)
        {
            await transaction.RollbackAsync(cancellationToken);
            return false;
        }

        using var updateCommand = connection.CreateCommand();
        updateCommand.Transaction = transaction;
        updateCommand.CommandText = """
            UPDATE sessions
            SET revoked_on = CURRENT_TIMESTAMP
            WHERE token_jti = @tokenJti AND revoked_on IS NULL;
            """;
        updateCommand.Parameters.AddWithValue("@tokenJti", tokenJti);
        await updateCommand.ExecuteNonQueryAsync(cancellationToken);

        using var trackingCommand = connection.CreateCommand();
        trackingCommand.Transaction = transaction;
        trackingCommand.CommandText = """
            INSERT INTO userlogintracking (user_id, login_status)
            VALUES (@userId, 'LOGOUT');
            """;
        trackingCommand.Parameters.AddWithValue("@userId", Convert.ToInt64(userId));
        await trackingCommand.ExecuteNonQueryAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);
        _logger.LogInformation("Revoked session for user ID {UserId}.", Convert.ToInt64(userId));
        return true;
    }

    public async Task<bool> IsSessionActiveAsync(
        string tokenJti,
        CancellationToken cancellationToken)
    {
        using var connection = await _database.OpenConnectionAsync(cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT EXISTS(
                SELECT 1
                FROM sessions s
                INNER JOIN users u ON u.user_id = s.user_id
                WHERE s.token_jti = @tokenJti
                  AND s.revoked_on IS NULL
                  AND s.expires_on > CURRENT_TIMESTAMP
                  AND u.is_active = 1
                  AND u.is_locked = 0
            );
            """;
        command.Parameters.AddWithValue("@tokenJti", tokenJti);
        return Convert.ToBoolean(await command.ExecuteScalarAsync(cancellationToken));
    }

    private static bool IsNull(DbDataReader reader, string columnName)
        => reader.IsDBNull(reader.GetOrdinal(columnName));

    private static UserSummaryDTO ReadUserSummary(DbDataReader reader)
        => new()
        {
            UserId = ReadInt64(reader, "user_id"),
            Username = ReadString(reader, "username"),
            Email = ReadString(reader, "email"),
            FirstName = ReadString(reader, "first_name"),
            LastName = ReadString(reader, "last_name"),
            Phone = IsNull(reader, "phone") ? string.Empty : ReadString(reader, "phone"),
            PortalId = IsNull(reader, "portal_id") ? null : ReadInt64(reader, "portal_id"),
            PortalName = IsNull(reader, "portal_name") ? null : ReadString(reader, "portal_name"),
            IsActive = ReadBoolean(reader, "is_active"),
            IsLocked = ReadBoolean(reader, "is_locked")
        };

    private static async Task<bool> UserExistsAsync(
        MySqlConnection connection,
        long userId,
        CancellationToken cancellationToken)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT EXISTS(SELECT 1 FROM users WHERE user_id = @userId);";
        command.Parameters.AddWithValue("@userId", userId);
        return Convert.ToBoolean(await command.ExecuteScalarAsync(cancellationToken));
    }

    private static long ReadInt64(DbDataReader reader, string columnName)
        => reader.GetInt64(reader.GetOrdinal(columnName));

    private static string ReadString(DbDataReader reader, string columnName)
        => reader.GetString(reader.GetOrdinal(columnName));

    private static bool ReadBoolean(DbDataReader reader, string columnName)
        => reader.GetBoolean(reader.GetOrdinal(columnName));
}