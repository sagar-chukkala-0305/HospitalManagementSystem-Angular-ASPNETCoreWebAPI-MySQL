using System.Data.Common;
using HospitalManagement.DAL.Database;
using HospitalManagement.DAL.Exceptions;
using HospitalManagement.DAL.Interfaces;
using HospitalManagement.DTO.Auth;

namespace HospitalManagement.DAL.Repositories;

public sealed class PortalRepository : IPortalRepository
{
    private readonly AdminDbContext _database;

    public PortalRepository(AdminDbContext database)
    {
        _database = database;
    }

    public async Task<List<PortalDTO>> GetPortalsAsync(
        string? searchTerm,
        CancellationToken cancellationToken)
    {
        using var connection = await _database.OpenConnectionAsync(cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT portal_id, portal_name, portal_alias, is_active
            FROM portals
            WHERE @searchTerm IS NULL
               OR portal_name LIKE CONCAT('%', @searchTerm, '%')
               OR portal_alias LIKE CONCAT('%', @searchTerm, '%')
            ORDER BY portal_name, portal_id;
            """;
        command.Parameters.AddWithValue(
            "@searchTerm",
            string.IsNullOrWhiteSpace(searchTerm) ? DBNull.Value : searchTerm.Trim());

        var portals = new List<PortalDTO>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            portals.Add(ReadPortal(reader));
        }

        return portals;
    }

    public async Task<PortalDTO?> GetPortalByIdAsync(
        long portalId,
        CancellationToken cancellationToken)
    {
        using var connection = await _database.OpenConnectionAsync(cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT portal_id, portal_name, portal_alias, is_active
            FROM portals
            WHERE portal_id = @portalId
            LIMIT 1;
            """;
        command.Parameters.AddWithValue("@portalId", portalId);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? ReadPortal(reader) : null;
    }

    public async Task<long> CreatePortalAsync(
        CreatePortalRequestDTO request,
        CancellationToken cancellationToken)
    {
        using (var checkConnection = await _database.OpenConnectionAsync(cancellationToken))
        using (var existsCommand = checkConnection.CreateCommand())
        {
            existsCommand.CommandText = """
                SELECT EXISTS(
                    SELECT 1
                    FROM portals
                    WHERE portal_alias = @portalAlias OR database_name = @databaseName
                );
                """;
            existsCommand.Parameters.AddWithValue("@portalAlias", request.PortalAlias.Trim());
            existsCommand.Parameters.AddWithValue("@databaseName", request.DatabaseName.Trim());
            if (Convert.ToBoolean(await existsCommand.ExecuteScalarAsync(cancellationToken)))
            {
                throw new ResourceConflictException("The portal alias or database name is already in use.");
            }
        }

        await _database.ProvisionPortalDatabaseAsync(request.DatabaseName.Trim(), cancellationToken);

        using var connection = await _database.OpenConnectionAsync(cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO portals (portal_name, portal_alias, database_name, is_active)
            VALUES (@portalName, @portalAlias, @databaseName, @isActive);
            """;
        AddParameters(command, request);
        await command.ExecuteNonQueryAsync(cancellationToken);
        return command.LastInsertedId;
    }

    public async Task<bool> UpdatePortalAsync(
        long portalId,
        UpdatePortalRequestDTO request,
        CancellationToken cancellationToken)
    {
        using var connection = await _database.OpenConnectionAsync(cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE portals
            SET portal_name = @portalName,
                portal_alias = @portalAlias,
                is_active = @isActive
            WHERE portal_id = @portalId;
            """;
        command.Parameters.AddWithValue("@portalName", request.PortalName.Trim());
        command.Parameters.AddWithValue("@portalAlias", request.PortalAlias.Trim());
        command.Parameters.AddWithValue("@isActive", request.IsActive);
        command.Parameters.AddWithValue("@portalId", portalId);
        var updated = await command.ExecuteNonQueryAsync(cancellationToken);
        if (updated > 0)
        {
            return true;
        }

        return await GetPortalByIdAsync(portalId, cancellationToken) is not null;
    }

    public async Task<bool> DeletePortalAsync(long portalId, CancellationToken cancellationToken)
    {
        using var connection = await _database.OpenConnectionAsync(cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE portals
            SET is_active = 0
            WHERE portal_id = @portalId;
            """;
        command.Parameters.AddWithValue("@portalId", portalId);
        var updated = await command.ExecuteNonQueryAsync(cancellationToken);
        if (updated > 0)
        {
            return true;
        }

        using var existsCommand = connection.CreateCommand();
        existsCommand.CommandText = "SELECT EXISTS(SELECT 1 FROM portals WHERE portal_id = @portalId);";
        existsCommand.Parameters.AddWithValue("@portalId", portalId);
        return Convert.ToBoolean(await existsCommand.ExecuteScalarAsync(cancellationToken));
    }

    private static void AddParameters(
        MySql.Data.MySqlClient.MySqlCommand command,
        CreatePortalRequestDTO request)
    {
        command.Parameters.AddWithValue("@portalName", request.PortalName.Trim());
        command.Parameters.AddWithValue("@portalAlias", request.PortalAlias.Trim());
        command.Parameters.AddWithValue("@databaseName", request.DatabaseName.Trim());
        command.Parameters.AddWithValue("@isActive", request.IsActive);
    }

    private static PortalDTO ReadPortal(DbDataReader reader)
        => new()
        {
            PortalId = reader.GetInt64(reader.GetOrdinal("portal_id")),
            PortalName = reader.GetString(reader.GetOrdinal("portal_name")),
            PortalAlias = reader.GetString(reader.GetOrdinal("portal_alias")),
            IsActive = reader.GetBoolean(reader.GetOrdinal("is_active"))
        };
}
