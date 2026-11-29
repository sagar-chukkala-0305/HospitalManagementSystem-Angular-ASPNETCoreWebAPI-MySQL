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
                   phone, is_active, is_locked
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
            FROM portals p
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
            WHERE p.is_active = 1
              AND (r.role_id IS NOT NULL OR uf.user_facility_id IS NOT NULL)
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

    public async Task<List<string>> GetAuthorizationPermissionsAsync(
        long userId,
        CancellationToken cancellationToken)
    {
        using var connection = await _database.OpenConnectionAsync(cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT DISTINCT COALESCE(ur.portal_id, f.portal_id) AS scope_portal_id,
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
            var scope = reader.IsDBNull(portalIdOrdinal)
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
        CancellationToken cancellationToken)
    {
        using var connection = await _database.OpenConnectionAsync(cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT user_id, username, email, first_name, last_name, phone, is_active, is_locked
            FROM users
            WHERE @searchTerm IS NULL
               OR username LIKE CONCAT('%', @searchTerm, '%')
               OR email LIKE CONCAT('%', @searchTerm, '%')
               OR first_name LIKE CONCAT('%', @searchTerm, '%')
               OR last_name LIKE CONCAT('%', @searchTerm, '%')
            ORDER BY last_name, first_name, user_id;
            """;
        command.Parameters.AddWithValue(
            "@searchTerm",
            string.IsNullOrWhiteSpace(searchTerm) ? DBNull.Value : searchTerm.Trim());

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
            SELECT user_id, username, email, first_name, last_name, phone, is_active, is_locked
            FROM users
            WHERE user_id = @userId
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
                (username, email, password_hash, first_name, last_name, phone)
            VALUES
                (@username, @email, @passwordHash, @firstName, @lastName, @phone);
            """;
        command.Parameters.AddWithValue("@username", request.Username.Trim());
        command.Parameters.AddWithValue("@email", request.Email.Trim());
        command.Parameters.AddWithValue("@passwordHash", passwordHash);
        command.Parameters.AddWithValue("@firstName", request.FirstName.Trim());
        command.Parameters.AddWithValue("@lastName", request.LastName.Trim());
        command.Parameters.AddWithValue("@phone", request.Phone is null ? DBNull.Value : request.Phone.Trim());
        await command.ExecuteNonQueryAsync(cancellationToken);
        return command.LastInsertedId;
    }

    public async Task<bool> UpdateUserAsync(
        long userId,
        UpdateUserRequestDTO request,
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
                is_active = @isActive,
                is_locked = @isLocked,
                updated_on = CURRENT_TIMESTAMP
            WHERE user_id = @userId;
            """;
        command.Parameters.AddWithValue("@userId", userId);
        command.Parameters.AddWithValue("@username", request.Username.Trim());
        command.Parameters.AddWithValue("@email", request.Email.Trim());
        command.Parameters.AddWithValue("@firstName", request.FirstName.Trim());
        command.Parameters.AddWithValue("@lastName", request.LastName.Trim());
        command.Parameters.AddWithValue("@phone", request.Phone is null ? DBNull.Value : request.Phone.Trim());
        command.Parameters.AddWithValue("@isActive", request.IsActive);
        command.Parameters.AddWithValue("@isLocked", request.IsLocked);
        var affectedRows = await command.ExecuteNonQueryAsync(cancellationToken);
        return affectedRows > 0 || await UserExistsAsync(connection, userId, cancellationToken);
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
            FROM userfacilities uf
            INNER JOIN facilities f ON f.facility_id = uf.facility_id
            WHERE uf.user_id = @userId
              AND uf.facility_id = @facilityId
              AND uf.is_active = 1
              AND f.portal_id = @portalId
              AND f.is_active = 1
            LIMIT 1;
            """;
        command.Parameters.AddWithValue("@userId", userId);
        command.Parameters.AddWithValue("@facilityId", request.FacilityId);
        command.Parameters.AddWithValue("@portalId", request.PortalId);
        return await command.ExecuteScalarAsync(cancellationToken) is not null;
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
                FROM sessions
                WHERE token_jti = @tokenJti
                  AND revoked_on IS NULL
                  AND expires_on > CURRENT_TIMESTAMP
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