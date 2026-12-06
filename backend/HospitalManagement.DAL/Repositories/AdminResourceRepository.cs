using System.Data.Common;
using System.Text.Json;
using HospitalManagement.DAL.Database;
using HospitalManagement.DAL.Interfaces;
using HospitalManagement.DTO.Auth;

namespace HospitalManagement.DAL.Repositories;

public sealed class AdminResourceRepository : IAdminResourceRepository
{
    private sealed record ResourceDefinition(
        string Table,
        string IdColumn,
        string[] Columns,
        string[] WritableColumns,
        string[] SearchColumns,
        bool SoftDelete,
        bool ReadOnly = false);

    private static readonly IReadOnlyDictionary<string, ResourceDefinition> Resources =
        new Dictionary<string, ResourceDefinition>(StringComparer.OrdinalIgnoreCase)
        {
            ["userfacilities"] = new(
                "userfacilities", "user_facility_id",
                ["user_facility_id", "user_id", "facility_id", "is_default", "is_active"],
                ["user_id", "facility_id", "is_default", "is_active"],
                ["user_id", "facility_id"], true),
            ["specialties"] = new(
                "specialties", "specialty_id",
                ["specialty_id", "specialty_name", "is_active"],
                ["specialty_name", "is_active"],
                ["specialty_name"], true),
            ["userspecialties"] = new(
                "userspecialties", "user_specialty_id",
                ["user_specialty_id", "user_id", "specialty_id"],
                ["user_id", "specialty_id"],
                ["user_id", "specialty_id"], false),
            ["roles"] = new(
                "roles", "role_id",
                ["role_id", "role_name", "role_description", "is_active"],
                ["role_name", "role_description", "is_active"],
                ["role_name", "role_description"], true),
            ["userroles"] = new(
                "userroles", "user_role_id",
                ["user_role_id", "user_id", "role_id", "portal_id", "facility_id"],
                ["user_id", "role_id", "portal_id", "facility_id"],
                ["user_id", "role_id", "portal_id", "facility_id"], false),
            ["patientaccounts"] = new(
                "patient_accounts", "patient_account_id",
                ["patient_account_id", "user_id", "portal_id", "facility_id", "patient_id"],
                ["user_id", "portal_id", "facility_id", "patient_id"],
                ["user_id", "portal_id", "facility_id", "patient_id"], false),
            ["authorization"] = new(
                "authorization", "authorization_id",
                ["authorization_id", "role_id", "tab_id", "can_view", "can_create", "can_update", "can_delete", "can_export"],
                ["role_id", "tab_id", "can_view", "can_create", "can_update", "can_delete", "can_export"],
                ["role_id", "tab_id"], false),
            ["sessions"] = new(
                "sessions", "session_id",
                ["session_id", "user_id", "portal_id", "facility_id", "created_on", "expires_on", "revoked_on", "ip_address", "user_agent"],
                [], ["user_id", "portal_id", "facility_id"], false, true),
            ["userlogintracking"] = new(
                "userlogintracking", "login_tracking_id",
                ["login_tracking_id", "user_id", "username_entered", "portal_id", "login_status", "failure_reason", "ip_address", "user_agent", "logged_on"],
                [], ["user_id", "username_entered", "portal_id", "login_status"], false, true),
            ["authentication"] = new(
                "authentication", "authentication_id",
                ["authentication_id", "user_id", "auth_type", "expires_on", "verified_on", "created_on"],
                [], ["user_id", "auth_type"], false, true),
            ["tabs"] = new(
                "tabs", "tab_id",
                ["tab_id", "tab_name", "tab_key", "route_path", "module_id", "display_order", "is_default_dashboard", "is_active"],
                [], ["tab_name", "tab_key"], false, true)
        };

    private readonly AdminDbContext _database;

    public AdminResourceRepository(AdminDbContext database)
    {
        _database = database;
    }

    public async Task<IReadOnlyList<AdminRecordDTO>> GetAllAsync(
        string resource,
        string? searchTerm,
        long? portalId,
        CancellationToken cancellationToken)
    {
        var definition = GetDefinition(resource);
        if (IsAuditResource(resource))
        {
            return await GetLatestAuditRecordsAsync(resource, searchTerm, cancellationToken);
        }
        if (resource.Equals("userfacilities", StringComparison.OrdinalIgnoreCase))
        {
            return await GetUserFacilityRecordsAsync(searchTerm, portalId, cancellationToken);
        }

        using var connection = await _database.OpenConnectionAsync(cancellationToken);
        using var command = connection.CreateCommand();
        var conditions = new List<string>();
        if ((string.Equals(resource, "userroles", StringComparison.OrdinalIgnoreCase)
             || string.Equals(resource, "patientaccounts", StringComparison.OrdinalIgnoreCase))
            && portalId.HasValue)
        {
            conditions.Add("portal_id = @portalId");
            command.Parameters.AddWithValue("@portalId", portalId.Value);
        }
        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            conditions.Add("(" + string.Join(" OR ", definition.SearchColumns
                .Select((column, index) => $"CAST({column} AS CHAR) LIKE @search{index}")) + ")");
            for (var index = 0; index < definition.SearchColumns.Length; index++)
            {
                command.Parameters.AddWithValue($"@search{index}", $"%{searchTerm.Trim()}%");
            }
        }

        var whereClause = conditions.Count == 0 ? string.Empty : $" WHERE {string.Join(" AND ", conditions)}";
        command.CommandText =
            $"SELECT {string.Join(", ", definition.Columns)} FROM {definition.Table}{whereClause} " +
            $"ORDER BY {definition.IdColumn} DESC";
        var records = new List<AdminRecordDTO>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            records.Add(ReadRecord(reader, definition));
        }

        return records;
    }

    private async Task<IReadOnlyList<AdminRecordDTO>> GetLatestAuditRecordsAsync(
        string resource,
        string? searchTerm,
        CancellationToken cancellationToken)
    {
        var searchFilter = string.IsNullOrWhiteSpace(searchTerm)
            ? string.Empty
            : resource.ToLowerInvariant() switch
            {
                "sessions" => """
                    WHERE COALESCE(u.username, '') LIKE @search
                       OR COALESCE(p.portal_name, '') LIKE @search
                       OR COALESCE(f.facility_name, '') LIKE @search
                    """,
                "userlogintracking" => """
                    WHERE COALESCE(u.username, t.username_entered, '') LIKE @search
                       OR COALESCE(p.portal_name, '') LIKE @search
                       OR COALESCE(f.facility_name, '') LIKE @search
                       OR COALESCE(t.login_status, '') LIKE @search
                    """,
                _ => """
                    WHERE COALESCE(u.username, '') LIKE @search
                       OR COALESCE(a.auth_type, '') LIKE @search
                       OR COALESCE(p.portal_name, '') LIKE @search
                       OR COALESCE(f.facility_name, '') LIKE @search
                    """
            };

        var query = resource.ToLowerInvariant() switch
        {
            "sessions" => """
                SELECT s.session_id, s.user_id, u.username,
                       s.portal_id, p.portal_name, s.facility_id, f.facility_name,
                       s.created_on, s.expires_on, s.revoked_on, s.ip_address, s.user_agent
                FROM sessions s
                INNER JOIN (
                    SELECT user_id, MAX(session_id) AS session_id
                    FROM sessions
                    GROUP BY user_id
                ) latest ON latest.session_id = s.session_id
                LEFT JOIN users u ON u.user_id = s.user_id
                LEFT JOIN portals p ON p.portal_id = s.portal_id
                LEFT JOIN facilities f ON f.facility_id = s.facility_id
                """ + searchFilter + " ORDER BY s.session_id DESC;",
            "userlogintracking" => """
                SELECT t.login_tracking_id, t.user_id,
                       COALESCE(u.username, t.username_entered) AS username,
                       COALESCE(t.portal_id, latest_session.portal_id) AS portal_id,
                       p.portal_name,
                       latest_session.facility_id, f.facility_name,
                       t.username_entered, t.login_status, t.failure_reason,
                       t.ip_address, t.user_agent, t.logged_on
                FROM userlogintracking t
                INNER JOIN (
                    SELECT user_id, MAX(login_tracking_id) AS login_tracking_id
                    FROM userlogintracking
                    WHERE user_id IS NOT NULL
                    GROUP BY user_id
                ) latest ON latest.login_tracking_id = t.login_tracking_id
                LEFT JOIN users u ON u.user_id = t.user_id
                LEFT JOIN (
                    SELECT s1.user_id, s1.portal_id, s1.facility_id
                    FROM sessions s1
                    INNER JOIN (
                        SELECT user_id, MAX(session_id) AS session_id
                        FROM sessions
                        GROUP BY user_id
                    ) latest_s ON latest_s.session_id = s1.session_id
                ) latest_session ON latest_session.user_id = t.user_id
                LEFT JOIN portals p ON p.portal_id = COALESCE(t.portal_id, latest_session.portal_id)
                LEFT JOIN facilities f ON f.facility_id = latest_session.facility_id
                """ + searchFilter + " ORDER BY t.login_tracking_id DESC;",
            _ => """
                SELECT a.authentication_id, a.user_id, u.username,
                       latest_session.portal_id, p.portal_name,
                       latest_session.facility_id, f.facility_name,
                       a.auth_type, a.expires_on, a.verified_on, a.created_on
                FROM authentication a
                INNER JOIN (
                    SELECT user_id, MAX(authentication_id) AS authentication_id
                    FROM authentication
                    WHERE user_id IS NOT NULL
                    GROUP BY user_id
                ) latest ON latest.authentication_id = a.authentication_id
                LEFT JOIN users u ON u.user_id = a.user_id
                LEFT JOIN (
                    SELECT s1.user_id, s1.portal_id, s1.facility_id
                    FROM sessions s1
                    INNER JOIN (
                        SELECT user_id, MAX(session_id) AS session_id
                        FROM sessions
                        GROUP BY user_id
                    ) latest_s ON latest_s.session_id = s1.session_id
                ) latest_session ON latest_session.user_id = a.user_id
                LEFT JOIN portals p ON p.portal_id = latest_session.portal_id
                LEFT JOIN facilities f ON f.facility_id = latest_session.facility_id
                """ + searchFilter + " ORDER BY a.authentication_id DESC;"
        };

        using var connection = await _database.OpenConnectionAsync(cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText = query;
        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            command.Parameters.AddWithValue("@search", $"%{searchTerm.Trim()}%");
        }

        var records = new List<AdminRecordDTO>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var fields = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
            for (var index = 0; index < reader.FieldCount; index++)
            {
                fields[reader.GetName(index)] = reader.IsDBNull(index) ? null : reader.GetValue(index);
            }

            var idColumn = resource.ToLowerInvariant() switch
            {
                "sessions" => "session_id",
                "userlogintracking" => "login_tracking_id",
                _ => "authentication_id"
            };
            records.Add(new AdminRecordDTO(Convert.ToInt64(fields[idColumn]), fields));
        }

        return records;
    }

    private static bool IsAuditResource(string resource)
        => resource.Equals("sessions", StringComparison.OrdinalIgnoreCase)
            || resource.Equals("userlogintracking", StringComparison.OrdinalIgnoreCase)
            || resource.Equals("authentication", StringComparison.OrdinalIgnoreCase);

    private async Task<IReadOnlyList<AdminRecordDTO>> GetUserFacilityRecordsAsync(
        string? searchTerm,
        long? portalId,
        CancellationToken cancellationToken)
    {
        using var connection = await _database.OpenConnectionAsync(cancellationToken);
        using var command = connection.CreateCommand();
        var conditions = new List<string>();
        if (portalId.HasValue)
        {
            conditions.Add("f.portal_id = @portalId");
            command.Parameters.AddWithValue("@portalId", portalId.Value);
        }
        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            conditions.Add("""
                (COALESCE(u.username, '') LIKE @search
                 OR COALESCE(f.facility_name, '') LIKE @search
                 OR CAST(uf.user_id AS CHAR) LIKE @search
                 OR CAST(uf.facility_id AS CHAR) LIKE @search)
                """);
            command.Parameters.AddWithValue("@search", $"%{searchTerm.Trim()}%");
        }

        var whereClause = conditions.Count == 0 ? string.Empty : $"WHERE {string.Join(" AND ", conditions)}";
        command.CommandText = $"""
            SELECT uf.user_facility_id, uf.user_id, u.username,
                   uf.facility_id, f.facility_name, f.portal_id,
                   uf.is_default, uf.is_active
            FROM userfacilities uf
            INNER JOIN facilities f ON f.facility_id = uf.facility_id
            LEFT JOIN users u ON u.user_id = uf.user_id
            {whereClause}
            ORDER BY uf.user_facility_id DESC;
            """;

        return await ReadJoinedRecordsAsync(command, "user_facility_id", cancellationToken);
    }

    private async Task<AdminRecordDTO?> GetUserFacilityByIdAsync(
        long id,
        CancellationToken cancellationToken)
    {
        using var connection = await _database.OpenConnectionAsync(cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT uf.user_facility_id, uf.user_id, u.username,
                   uf.facility_id, f.facility_name, f.portal_id,
                   uf.is_default, uf.is_active
            FROM userfacilities uf
            INNER JOIN facilities f ON f.facility_id = uf.facility_id
            LEFT JOIN users u ON u.user_id = uf.user_id
            WHERE uf.user_facility_id = @id
            LIMIT 1;
            """;
        command.Parameters.AddWithValue("@id", id);
        var records = await ReadJoinedRecordsAsync(command, "user_facility_id", cancellationToken);
        return records.FirstOrDefault();
    }

    private static async Task<IReadOnlyList<AdminRecordDTO>> ReadJoinedRecordsAsync(
        DbCommand command,
        string idColumn,
        CancellationToken cancellationToken)
    {
        var records = new List<AdminRecordDTO>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var fields = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
            for (var index = 0; index < reader.FieldCount; index++)
            {
                fields[reader.GetName(index)] = reader.IsDBNull(index) ? null : reader.GetValue(index);
            }

            records.Add(new AdminRecordDTO(Convert.ToInt64(fields[idColumn]), fields));
        }

        return records;
    }

    public async Task<AdminRecordDTO?> GetByIdAsync(
        string resource,
        long id,
        CancellationToken cancellationToken)
    {
        var definition = GetDefinition(resource);
        if (resource.Equals("userfacilities", StringComparison.OrdinalIgnoreCase))
        {
            return await GetUserFacilityByIdAsync(id, cancellationToken);
        }

        using var connection = await _database.OpenConnectionAsync(cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText =
            $"SELECT {string.Join(", ", definition.Columns)} FROM {definition.Table} " +
            $"WHERE {definition.IdColumn} = @id LIMIT 1";
        command.Parameters.AddWithValue("@id", id);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? ReadRecord(reader, definition) : null;
    }

    public async Task<long> CreateAsync(
        string resource,
        AdminRecordRequestDTO request,
        CancellationToken cancellationToken)
    {
        var definition = GetDefinition(resource);
        EnsureWritable(definition);
        var fields = GetWritableFields(definition, request);
        using var connection = await _database.OpenConnectionAsync(cancellationToken);
        using var command = connection.CreateCommand();
        var columns = string.Join(", ", fields.Select(field => field.Column));
        var parameters = string.Join(", ", fields.Select((_, index) => $"@value{index}"));
        command.CommandText = $"INSERT INTO {definition.Table} ({columns}) VALUES ({parameters})";
        AddFieldParameters(command, fields);
        await command.ExecuteNonQueryAsync(cancellationToken);
        return command.LastInsertedId;
    }

    public async Task<bool> UpdateAsync(
        string resource,
        long id,
        AdminRecordRequestDTO request,
        CancellationToken cancellationToken)
    {
        var definition = GetDefinition(resource);
        EnsureWritable(definition);
        var fields = GetWritableFields(definition, request);
        using var connection = await _database.OpenConnectionAsync(cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText =
            $"UPDATE {definition.Table} SET " +
            string.Join(", ", fields.Select((field, index) => $"{field.Column} = @value{index}")) +
            $" WHERE {definition.IdColumn} = @id";
        AddFieldParameters(command, fields);
        command.Parameters.AddWithValue("@id", id);
        if (await command.ExecuteNonQueryAsync(cancellationToken) > 0)
        {
            return true;
        }

        using var existsCommand = connection.CreateCommand();
        existsCommand.CommandText =
            $"SELECT EXISTS(SELECT 1 FROM {definition.Table} WHERE {definition.IdColumn} = @id)";
        existsCommand.Parameters.AddWithValue("@id", id);
        return Convert.ToBoolean(await existsCommand.ExecuteScalarAsync(cancellationToken));
    }

    public async Task<bool> DeleteAsync(
        string resource,
        long id,
        CancellationToken cancellationToken)
    {
        var definition = GetDefinition(resource);
        EnsureWritable(definition);
        using var connection = await _database.OpenConnectionAsync(cancellationToken);
        using var command = connection.CreateCommand();
        if (definition.SoftDelete)
        {
            command.CommandText =
                $"UPDATE {definition.Table} SET is_active = 0 WHERE {definition.IdColumn} = @id";
        }
        else
        {
            command.CommandText = $"DELETE FROM {definition.Table} WHERE {definition.IdColumn} = @id";
        }

        command.Parameters.AddWithValue("@id", id);
        return await command.ExecuteNonQueryAsync(cancellationToken) > 0;
    }

    public async Task<bool> RevokeSessionAsync(long sessionId, CancellationToken cancellationToken)
    {
        using var connection = await _database.OpenConnectionAsync(cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE sessions
            SET revoked_on = CURRENT_TIMESTAMP
            WHERE session_id = @sessionId
              AND revoked_on IS NULL;
            """;
        command.Parameters.AddWithValue("@sessionId", sessionId);
        return await command.ExecuteNonQueryAsync(cancellationToken) > 0;
    }

    private static ResourceDefinition GetDefinition(string resource)
        => Resources.TryGetValue(resource, out var definition)
            ? definition
            : throw new ArgumentException("Unsupported administration resource.", nameof(resource));

    private static void EnsureWritable(ResourceDefinition definition)
    {
        if (definition.ReadOnly)
        {
            throw new NotSupportedException("This resource is immutable; use its supported lifecycle action.");
        }
    }

    private static List<(string Column, object? Value)> GetWritableFields(
        ResourceDefinition definition,
        AdminRecordRequestDTO request)
    {
        if (request.Fields.Count == 0)
        {
            throw new ArgumentException("At least one field is required.", nameof(request));
        }

        var fields = new List<(string Column, object? Value)>();
        foreach (var (name, value) in request.Fields)
        {
            var column = ToSnakeCase(name);
            if (!definition.WritableColumns.Contains(column, StringComparer.OrdinalIgnoreCase))
            {
                throw new ArgumentException($"Field '{name}' is not writable for this resource.", nameof(request));
            }

            fields.Add((column, ConvertJsonValue(value)));
        }

        return fields;
    }

    private static void AddFieldParameters(
        MySql.Data.MySqlClient.MySqlCommand command,
        IReadOnlyList<(string Column, object? Value)> fields)
    {
        for (var index = 0; index < fields.Count; index++)
        {
            command.Parameters.AddWithValue(
                $"@value{index}",
                fields[index].Value ?? DBNull.Value);
        }
    }

    private static object? ConvertJsonValue(JsonElement value)
        => value.ValueKind switch
        {
            JsonValueKind.Null => null,
            JsonValueKind.String => value.GetString(),
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.Number when value.TryGetInt64(out var number) => number,
            JsonValueKind.Number => value.GetDecimal(),
            _ => throw new ArgumentException("Nested JSON values are not supported.")
        };

    private static string ToSnakeCase(string value)
    {
        var characters = new List<char>(value.Length + 4);
        foreach (var character in value)
        {
            if (char.IsUpper(character))
            {
                characters.Add('_');
                characters.Add(char.ToLowerInvariant(character));
            }
            else
            {
                characters.Add(char.ToLowerInvariant(character));
            }
        }

        return new string(characters.ToArray()).TrimStart('_');
    }

    private static AdminRecordDTO ReadRecord(DbDataReader reader, ResourceDefinition definition)
    {
        var fields = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        foreach (var column in definition.Columns)
        {
            var ordinal = reader.GetOrdinal(column);
            fields[column] = reader.IsDBNull(ordinal) ? null : reader.GetValue(ordinal);
        }

        return new AdminRecordDTO(
            Convert.ToInt64(fields[definition.IdColumn]),
            fields);
    }
}
