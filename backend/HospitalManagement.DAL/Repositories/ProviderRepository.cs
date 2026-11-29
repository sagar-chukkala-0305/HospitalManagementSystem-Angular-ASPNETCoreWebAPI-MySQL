using System.Data.Common;
using HospitalManagement.DAL.Database;
using HospitalManagement.DAL.Interfaces;
using HospitalManagement.DTO.Common;
using HospitalManagement.DTO.Provider;

namespace HospitalManagement.DAL.Repositories;

public sealed class ProviderRepository : IProviderRepository
{
    private readonly AdminDbContext _database;

    public ProviderRepository(AdminDbContext database)
    {
        _database = database;
    }

    public async Task<List<ProviderDTO>> GetActiveProvidersAsync(
        long portalId,
        long facilityId,
        CancellationToken cancellationToken)
    {
        var facilityName = await GetFacilityNameAsync(portalId, facilityId, cancellationToken)
            ?? throw new KeyNotFoundException("The selected facility could not be found.");
        using var connection = await _database.OpenPortalConnectionAsync(portalId, cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT provider_id, portal_id, facility_id, first_name, last_name, specialty,
                   npi, phone, email, is_active, created_on, updated_on
            FROM providers
            WHERE portal_id = @portalId
              AND facility_id = @facilityId
              AND is_active = 1
            ORDER BY last_name, first_name, provider_id;
            """;
        command.Parameters.AddWithValue("@portalId", portalId);
        command.Parameters.AddWithValue("@facilityId", facilityId);
        var providers = new List<ProviderDTO>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var provider = ReadProvider(reader);
            provider.FacilityName = facilityName;
            providers.Add(provider);
        }

        return providers;
    }

    public async Task<ApiResponse<PagedResult<ProviderDTO>>> GetProvidersAsync(
        ProviderListRequestDTO request,
        CancellationToken cancellationToken)
    {
        var facilityName = await GetFacilityNameAsync(
            request.PortalId, request.FacilityId, cancellationToken);
        if (facilityName is null)
        {
            return ApiResponse<PagedResult<ProviderDTO>>.Fail(
                "The selected facility could not be found.");
        }

        var pageNumber = Math.Max(1, request.PageNumber);
        var pageSize = Math.Clamp(request.PageSize, 1, 100);
        var searchTerm = string.IsNullOrWhiteSpace(request.SearchTerm)
            ? null
            : request.SearchTerm.Trim();
        using var connection = await _database.OpenPortalConnectionAsync(
            request.PortalId, cancellationToken);
        using var countCommand = connection.CreateCommand();
        countCommand.CommandText = """
            SELECT COUNT(*)
            FROM providers
            WHERE portal_id = @portalId
              AND facility_id = @facilityId
              AND (@searchTerm IS NULL
                   OR CAST(provider_id AS CHAR) LIKE CONCAT('%', @searchTerm, '%')
                   OR first_name LIKE CONCAT('%', @searchTerm, '%')
                   OR last_name LIKE CONCAT('%', @searchTerm, '%')
                   OR specialty LIKE CONCAT('%', @searchTerm, '%')
                   OR npi LIKE CONCAT('%', @searchTerm, '%')
                   OR phone LIKE CONCAT('%', @searchTerm, '%')
                   OR email LIKE CONCAT('%', @searchTerm, '%'));
            """;
        AddListParameters(countCommand, request, searchTerm);
        var totalCount = Convert.ToInt32(
            await countCommand.ExecuteScalarAsync(cancellationToken));

        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT provider_id, portal_id, facility_id, first_name, last_name, specialty,
                   npi, phone, email, is_active, created_on, updated_on
            FROM providers
            WHERE portal_id = @portalId
              AND facility_id = @facilityId
              AND (@searchTerm IS NULL
                   OR CAST(provider_id AS CHAR) LIKE CONCAT('%', @searchTerm, '%')
                   OR first_name LIKE CONCAT('%', @searchTerm, '%')
                   OR last_name LIKE CONCAT('%', @searchTerm, '%')
                   OR specialty LIKE CONCAT('%', @searchTerm, '%')
                   OR npi LIKE CONCAT('%', @searchTerm, '%')
                   OR phone LIKE CONCAT('%', @searchTerm, '%')
                   OR email LIKE CONCAT('%', @searchTerm, '%'))
            ORDER BY last_name, first_name, provider_id
            LIMIT @pageSize OFFSET @offset;
            """;
        AddListParameters(command, request, searchTerm);
        command.Parameters.AddWithValue("@pageSize", pageSize);
        command.Parameters.AddWithValue("@offset", (pageNumber - 1) * pageSize);

        var result = new PagedResult<ProviderDTO>
        {
            TotalCount = totalCount,
            PageNumber = pageNumber,
            PageSize = pageSize
        };
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var provider = ReadProvider(reader);
            provider.FacilityName = facilityName;
            result.Items.Add(provider);
        }

        return ApiResponse<PagedResult<ProviderDTO>>.Ok(result);
    }

    public async Task<ApiResponse<ProviderDTO>> GetProviderByIdAsync(
        long providerId,
        long portalId,
        long facilityId,
        CancellationToken cancellationToken)
    {
        var facilityName = await GetFacilityNameAsync(portalId, facilityId, cancellationToken);
        if (facilityName is null)
        {
            return ApiResponse<ProviderDTO>.Fail("The selected facility could not be found.");
        }

        using var connection = await _database.OpenPortalConnectionAsync(portalId, cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT provider_id, portal_id, facility_id, first_name, last_name, specialty,
                   npi, phone, email, is_active, created_on, updated_on
            FROM providers
            WHERE provider_id = @providerId
              AND portal_id = @portalId
              AND facility_id = @facilityId
            LIMIT 1;
            """;
        command.Parameters.AddWithValue("@providerId", providerId);
        command.Parameters.AddWithValue("@portalId", portalId);
        command.Parameters.AddWithValue("@facilityId", facilityId);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return ApiResponse<ProviderDTO>.Fail("Provider not found.");
        }

        var provider = ReadProvider(reader);
        provider.FacilityName = facilityName;
        return ApiResponse<ProviderDTO>.Ok(provider);
    }

    public async Task<ApiResponse<ProviderDTO>> CreateProviderAsync(
        ProviderWriteRequestDTO request,
        CancellationToken cancellationToken)
    {
        if (await GetFacilityNameAsync(request.PortalId, request.FacilityId, cancellationToken) is null)
        {
            return ApiResponse<ProviderDTO>.Fail("The selected facility could not be found.");
        }

        using var connection = await _database.OpenPortalConnectionAsync(
            request.PortalId, cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO providers
                (portal_id, facility_id, first_name, last_name, specialty, npi, phone, email, is_active)
            VALUES
                (@portalId, @facilityId, @firstName, @lastName, @specialty, @npi, @phone, @email, @isActive);
            """;
        AddWriteParameters(command, request);
        await command.ExecuteNonQueryAsync(cancellationToken);

        var created = await GetProviderByIdAsync(
            command.LastInsertedId, request.PortalId, request.FacilityId, cancellationToken);
        return created.Success && created.Data is not null
            ? ApiResponse<ProviderDTO>.Ok(created.Data, "Provider created successfully.")
            : ApiResponse<ProviderDTO>.Fail("The provider was created but could not be loaded.");
    }

    public async Task<ApiResponse<ProviderDTO>> UpdateProviderAsync(
        long providerId,
        ProviderWriteRequestDTO request,
        CancellationToken cancellationToken)
    {
        if (await GetFacilityNameAsync(request.PortalId, request.FacilityId, cancellationToken) is null)
        {
            return ApiResponse<ProviderDTO>.Fail("The selected facility could not be found.");
        }

        using var connection = await _database.OpenPortalConnectionAsync(
            request.PortalId, cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE providers
            SET first_name = @firstName,
                last_name = @lastName,
                specialty = @specialty,
                npi = @npi,
                phone = @phone,
                email = @email,
                is_active = @isActive,
                updated_on = CURRENT_TIMESTAMP
            WHERE provider_id = @providerId
              AND portal_id = @portalId
              AND facility_id = @facilityId;
            """;
        AddWriteParameters(command, request);
        command.Parameters.AddWithValue("@providerId", providerId);
        if (await command.ExecuteNonQueryAsync(cancellationToken) == 0)
        {
            var existing = await GetProviderByIdAsync(
                providerId, request.PortalId, request.FacilityId, cancellationToken);
            if (!existing.Success)
            {
                return existing;
            }
        }

        var updated = await GetProviderByIdAsync(
            providerId, request.PortalId, request.FacilityId, cancellationToken);
        return updated.Success && updated.Data is not null
            ? ApiResponse<ProviderDTO>.Ok(updated.Data, "Provider updated successfully.")
            : ApiResponse<ProviderDTO>.Fail("The provider was updated but could not be loaded.");
    }

    public async Task<ApiResponse<ProviderDTO>> DeactivateProviderAsync(
        long providerId,
        long portalId,
        long facilityId,
        CancellationToken cancellationToken)
    {
        var existing = await GetProviderByIdAsync(
            providerId, portalId, facilityId, cancellationToken);
        if (!existing.Success || existing.Data is null)
        {
            return existing;
        }
        if (!existing.Data.IsActive)
        {
            return ApiResponse<ProviderDTO>.Ok(existing.Data, "Provider is already inactive.");
        }

        using var connection = await _database.OpenPortalConnectionAsync(portalId, cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE providers
            SET is_active = 0, updated_on = CURRENT_TIMESTAMP
            WHERE provider_id = @providerId
              AND portal_id = @portalId
              AND facility_id = @facilityId
              AND is_active = 1;
            """;
        command.Parameters.AddWithValue("@providerId", providerId);
        command.Parameters.AddWithValue("@portalId", portalId);
        command.Parameters.AddWithValue("@facilityId", facilityId);
        await command.ExecuteNonQueryAsync(cancellationToken);

        var deactivated = await GetProviderByIdAsync(
            providerId, portalId, facilityId, cancellationToken);
        return deactivated.Success && deactivated.Data is not null
            ? ApiResponse<ProviderDTO>.Ok(deactivated.Data, "Provider deactivated successfully.")
            : ApiResponse<ProviderDTO>.Fail("The provider could not be deactivated.");
    }

    private async Task<string?> GetFacilityNameAsync(
        long portalId,
        long facilityId,
        CancellationToken cancellationToken)
    {
        using var connection = await _database.OpenConnectionAsync(cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT facility_name
            FROM facilities
            WHERE facility_id = @facilityId
              AND portal_id = @portalId
              AND is_active = 1
            LIMIT 1;
            """;
        command.Parameters.AddWithValue("@facilityId", facilityId);
        command.Parameters.AddWithValue("@portalId", portalId);
        var value = await command.ExecuteScalarAsync(cancellationToken);
        return value is null or DBNull ? null : Convert.ToString(value);
    }

    private static void AddListParameters(
        MySql.Data.MySqlClient.MySqlCommand command,
        ProviderListRequestDTO request,
        string? searchTerm)
    {
        command.Parameters.AddWithValue("@portalId", request.PortalId);
        command.Parameters.AddWithValue("@facilityId", request.FacilityId);
        command.Parameters.AddWithValue(
            "@searchTerm", searchTerm is null ? DBNull.Value : searchTerm);
    }

    private static void AddWriteParameters(
        MySql.Data.MySqlClient.MySqlCommand command,
        ProviderWriteRequestDTO request)
    {
        command.Parameters.AddWithValue("@portalId", request.PortalId);
        command.Parameters.AddWithValue("@facilityId", request.FacilityId);
        command.Parameters.AddWithValue("@firstName", request.FirstName.Trim());
        command.Parameters.AddWithValue("@lastName", request.LastName.Trim());
        command.Parameters.AddWithValue("@specialty", OptionalValue(request.Specialty));
        command.Parameters.AddWithValue("@npi", OptionalValue(request.Npi));
        command.Parameters.AddWithValue("@phone", OptionalValue(request.Phone));
        command.Parameters.AddWithValue("@email", OptionalValue(request.Email));
        command.Parameters.AddWithValue("@isActive", request.IsActive);
    }

    private static object OptionalValue(string? value)
        => string.IsNullOrWhiteSpace(value) ? DBNull.Value : value.Trim();

    private static ProviderDTO ReadProvider(DbDataReader reader)
        => new()
        {
            ProviderId = reader.GetInt64(reader.GetOrdinal("provider_id")),
            PortalId = reader.GetInt64(reader.GetOrdinal("portal_id")),
            FacilityId = reader.GetInt64(reader.GetOrdinal("facility_id")),
            FirstName = reader.GetString(reader.GetOrdinal("first_name")),
            LastName = reader.GetString(reader.GetOrdinal("last_name")),
            Specialty = ReadNullableString(reader, "specialty"),
            Npi = ReadNullableString(reader, "npi"),
            Phone = ReadNullableString(reader, "phone"),
            Email = ReadNullableString(reader, "email"),
            IsActive = reader.GetBoolean(reader.GetOrdinal("is_active")),
            CreatedOn = reader.GetDateTime(reader.GetOrdinal("created_on")),
            UpdatedOn = ReadNullableDate(reader, "updated_on")
        };

    private static string ReadNullableString(DbDataReader reader, string columnName)
    {
        var ordinal = reader.GetOrdinal(columnName);
        return reader.IsDBNull(ordinal) ? string.Empty : reader.GetString(ordinal);
    }

    private static DateTime? ReadNullableDate(DbDataReader reader, string columnName)
    {
        var ordinal = reader.GetOrdinal(columnName);
        return reader.IsDBNull(ordinal) ? null : reader.GetDateTime(ordinal);
    }
}
