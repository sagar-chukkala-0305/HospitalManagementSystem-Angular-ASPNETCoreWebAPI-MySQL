using System.Data.Common;
using HospitalManagement.DAL.Database;
using HospitalManagement.DAL.Interfaces;
using HospitalManagement.DTO.Auth;
using MySql.Data.MySqlClient;

namespace HospitalManagement.DAL.Repositories;

public sealed class FacilityRepository : IFacilityRepository
{
    private readonly AdminDbContext _database;

    public FacilityRepository(AdminDbContext database)
    {
        _database = database;
    }

    public async Task<List<FacilityDTO>> GetFacilitiesAsync(
        long? userId,
        long? portalId,
        bool includeInactive,
        string? searchTerm,
        CancellationToken cancellationToken)
    {
        using var connection = await _database.OpenConnectionAsync(cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT DISTINCT f.facility_id, f.portal_id, f.facility_name, f.facility_code,
                   f.address_line1, f.address_line2, f.city, f.state, f.postal_code,
                   f.phone, f.is_active
            FROM facilities f
            LEFT JOIN userfacilities uf
                ON uf.facility_id = f.facility_id
                AND uf.user_id = @userId
                AND uf.is_active = 1
            WHERE (@includeInactive = 1 OR f.is_active = 1)
              AND (@userId IS NULL OR uf.user_facility_id IS NOT NULL)
              AND (@portalId IS NULL OR f.portal_id = @portalId)
              AND (@searchTerm IS NULL
                   OR f.facility_name LIKE CONCAT('%', @searchTerm, '%')
                   OR f.facility_code LIKE CONCAT('%', @searchTerm, '%')
                   OR f.city LIKE CONCAT('%', @searchTerm, '%')
                   OR f.state LIKE CONCAT('%', @searchTerm, '%'))
            ORDER BY f.facility_name;
            """;
        command.Parameters.AddWithValue("@userId", userId.HasValue ? userId.Value : DBNull.Value);
        command.Parameters.AddWithValue("@portalId", portalId.HasValue ? portalId.Value : DBNull.Value);
        command.Parameters.AddWithValue("@includeInactive", includeInactive);
        command.Parameters.AddWithValue(
            "@searchTerm",
            string.IsNullOrWhiteSpace(searchTerm) ? DBNull.Value : searchTerm.Trim());

        var facilities = new List<FacilityDTO>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            facilities.Add(ReadFacility(reader));
        }

        return facilities;
    }

    public async Task<FacilityDTO?> GetFacilityByIdAsync(
        long facilityId,
        CancellationToken cancellationToken)
    {
        using var connection = await _database.OpenConnectionAsync(cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT facility_id, portal_id, facility_name, facility_code,
                   address_line1, address_line2, city, state, postal_code,
                   phone, is_active
            FROM facilities
            WHERE facility_id = @facilityId
            LIMIT 1;
            """;
        command.Parameters.AddWithValue("@facilityId", facilityId);

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? ReadFacility(reader) : null;
    }

    public async Task<long> CreateFacilityAsync(
        CreateFacilityRequestDTO request,
        CancellationToken cancellationToken)
    {
        using var connection = await _database.OpenConnectionAsync(cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO facilities
                (portal_id, facility_name, facility_code, address_line1, address_line2,
                 city, state, postal_code, phone, is_active)
            VALUES
                (@portalId, @facilityName, @facilityCode, @addressLine1, @addressLine2,
                 @city, @state, @postalCode, @phone, @isActive);
            """;
        AddFacilityParameters(command, request);
        await command.ExecuteNonQueryAsync(cancellationToken);
        return command.LastInsertedId;
    }

    public async Task<bool> UpdateFacilityAsync(
        long facilityId,
        UpdateFacilityRequestDTO request,
        CancellationToken cancellationToken)
    {
        using var connection = await _database.OpenConnectionAsync(cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE facilities
            SET portal_id = @portalId,
                facility_name = @facilityName,
                facility_code = @facilityCode,
                address_line1 = @addressLine1,
                address_line2 = @addressLine2,
                city = @city,
                state = @state,
                postal_code = @postalCode,
                phone = @phone,
                is_active = @isActive
            WHERE facility_id = @facilityId;
            """;
        AddFacilityParameters(command, request);
        command.Parameters.AddWithValue("@facilityId", facilityId);
        var affectedRows = await command.ExecuteNonQueryAsync(cancellationToken);
        return affectedRows > 0 || await FacilityExistsAsync(connection, facilityId, cancellationToken);
    }

    public async Task<bool> DeleteFacilityAsync(long facilityId, CancellationToken cancellationToken)
    {
        using var connection = await _database.OpenConnectionAsync(cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE facilities
            SET is_active = 0
            WHERE facility_id = @facilityId;
            """;
        command.Parameters.AddWithValue("@facilityId", facilityId);
        var affectedRows = await command.ExecuteNonQueryAsync(cancellationToken);
        return affectedRows > 0 || await FacilityExistsAsync(connection, facilityId, cancellationToken);
    }

    private static void AddFacilityParameters(
        MySqlCommand command,
        CreateFacilityRequestDTO request)
    {
        command.Parameters.AddWithValue("@portalId", request.PortalId);
        command.Parameters.AddWithValue("@facilityName", request.FacilityName.Trim());
        command.Parameters.AddWithValue("@facilityCode", NullableText(request.FacilityCode));
        command.Parameters.AddWithValue("@addressLine1", NullableText(request.AddressLine1));
        command.Parameters.AddWithValue("@addressLine2", NullableText(request.AddressLine2));
        command.Parameters.AddWithValue("@city", NullableText(request.City));
        command.Parameters.AddWithValue("@state", NullableText(request.State));
        command.Parameters.AddWithValue("@postalCode", NullableText(request.PostalCode));
        command.Parameters.AddWithValue("@phone", NullableText(request.Phone));
        command.Parameters.AddWithValue("@isActive", request.IsActive);
    }

    private static void AddFacilityParameters(
        MySqlCommand command,
        UpdateFacilityRequestDTO request)
    {
        command.Parameters.AddWithValue("@portalId", request.PortalId);
        command.Parameters.AddWithValue("@facilityName", request.FacilityName.Trim());
        command.Parameters.AddWithValue("@facilityCode", NullableText(request.FacilityCode));
        command.Parameters.AddWithValue("@addressLine1", NullableText(request.AddressLine1));
        command.Parameters.AddWithValue("@addressLine2", NullableText(request.AddressLine2));
        command.Parameters.AddWithValue("@city", NullableText(request.City));
        command.Parameters.AddWithValue("@state", NullableText(request.State));
        command.Parameters.AddWithValue("@postalCode", NullableText(request.PostalCode));
        command.Parameters.AddWithValue("@phone", NullableText(request.Phone));
        command.Parameters.AddWithValue("@isActive", request.IsActive);
    }

    private static object NullableText(string? value)
        => string.IsNullOrWhiteSpace(value) ? DBNull.Value : value.Trim();

    private static FacilityDTO ReadFacility(DbDataReader reader)
        => new()
        {
            FacilityId = reader.GetInt64(reader.GetOrdinal("facility_id")),
            PortalId = reader.GetInt64(reader.GetOrdinal("portal_id")),
            FacilityName = reader.GetString(reader.GetOrdinal("facility_name")),
            FacilityCode = ReadNullableString(reader, "facility_code") ?? string.Empty,
            AddressLine1 = ReadNullableString(reader, "address_line1"),
            AddressLine2 = ReadNullableString(reader, "address_line2"),
            City = ReadNullableString(reader, "city"),
            State = ReadNullableString(reader, "state"),
            PostalCode = ReadNullableString(reader, "postal_code"),
            Phone = ReadNullableString(reader, "phone"),
            IsActive = reader.GetBoolean(reader.GetOrdinal("is_active"))
        };

    private static string? ReadNullableString(DbDataReader reader, string columnName)
    {
        var ordinal = reader.GetOrdinal(columnName);
        return reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);
    }

    private static async Task<bool> FacilityExistsAsync(
        MySqlConnection connection,
        long facilityId,
        CancellationToken cancellationToken)
    {
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT EXISTS(SELECT 1 FROM facilities WHERE facility_id = @facilityId);";
        command.Parameters.AddWithValue("@facilityId", facilityId);
        return Convert.ToBoolean(await command.ExecuteScalarAsync(cancellationToken));
    }
}
