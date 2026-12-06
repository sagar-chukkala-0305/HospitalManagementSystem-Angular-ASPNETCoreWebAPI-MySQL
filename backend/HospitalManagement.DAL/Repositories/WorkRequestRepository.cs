using System.Data.Common;
using HospitalManagement.DAL.Database;
using HospitalManagement.DAL.Interfaces;
using HospitalManagement.DTO.Workflow;

namespace HospitalManagement.DAL.Repositories;

public sealed class WorkRequestRepository : IWorkRequestRepository
{
    private readonly AdminDbContext _database;

    public WorkRequestRepository(AdminDbContext database)
    {
        _database = database;
    }

    public async Task<WorkRequestOptionsDTO> GetOptionsAsync(
        long portalId,
        CancellationToken cancellationToken)
    {
        using var connection = await _database.OpenPortalConnectionAsync(portalId, cancellationToken);
        var options = new WorkRequestOptionsDTO();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                SELECT patient_id,
                       CONCAT_WS(' ', first_name, last_name, CONCAT('(MRN ', medical_record_number, ')')) AS label
                FROM patients
                WHERE portal_id = @portalId AND is_active = 1
                ORDER BY last_name, first_name, patient_id;
                """;
            command.Parameters.AddWithValue("@portalId", portalId);
            var patients = new List<WorkRequestOptionDTO>();
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                patients.Add(new WorkRequestOptionDTO
                {
                    Id = reader.GetInt64(0),
                    Label = reader.GetString(1)
                });
            }
            options.Patients = patients;
        }

        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                SELECT provider_id,
                       CONCAT_WS(' ', first_name, last_name,
                           CASE WHEN specialty IS NULL OR specialty = '' THEN NULL ELSE CONCAT('(', specialty, ')') END) AS label
                FROM providers
                WHERE portal_id = @portalId AND is_active = 1
                ORDER BY last_name, first_name, provider_id;
                """;
            command.Parameters.AddWithValue("@portalId", portalId);
            var providers = new List<WorkRequestOptionDTO>();
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                providers.Add(new WorkRequestOptionDTO
                {
                    Id = reader.GetInt64(0),
                    Label = reader.GetString(1)
                });
            }
            options.Providers = providers;
        }

        return options;
    }

    public async Task<IReadOnlyList<WorkRequestDTO>> GetAllAsync(
        string queue,
        long portalId,
        long facilityId,
        string? searchTerm,
        CancellationToken cancellationToken)
    {
        var (table, nameColumn) = GetTable(queue);
        using var connection = await _database.OpenPortalConnectionAsync(portalId, cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT request.request_id, request.portal_id, request.facility_id,
                   request.patient_id,
                   CONCAT_WS(' ', patient.first_name, patient.last_name) AS patient_name,
                   request.provider_id,
                   CONCAT_WS(' ', provider.first_name, provider.last_name) AS provider_name,
                   request.{nameColumn} AS request_name, request.details, request.status,
                   request.requested_by_user_id, request.processed_by_user_id,
                   request.created_on, request.processed_on
            FROM {table}
            AS request
            LEFT JOIN patients AS patient
                ON patient.patient_id = request.patient_id
                AND patient.portal_id = request.portal_id
            LEFT JOIN providers AS provider
                ON provider.provider_id = request.provider_id
                AND provider.portal_id = request.portal_id
            WHERE request.portal_id = @portalId
              AND request.facility_id = @facilityId
              AND (@searchTerm IS NULL
                   OR request.{nameColumn} LIKE CONCAT('%', @searchTerm, '%')
                   OR COALESCE(request.details, '') LIKE CONCAT('%', @searchTerm, '%')
                   OR CAST(request.patient_id AS CHAR) LIKE CONCAT('%', @searchTerm, '%')
                   OR COALESCE(patient.first_name, '') LIKE CONCAT('%', @searchTerm, '%')
                   OR COALESCE(patient.last_name, '') LIKE CONCAT('%', @searchTerm, '%')
                   OR request.status LIKE CONCAT('%', @searchTerm, '%'))
            ORDER BY request.request_id DESC;
            """;
        command.Parameters.AddWithValue("@portalId", portalId);
        command.Parameters.AddWithValue("@facilityId", facilityId);
        command.Parameters.AddWithValue(
            "@searchTerm",
            string.IsNullOrWhiteSpace(searchTerm) ? DBNull.Value : searchTerm.Trim());

        var requests = new List<WorkRequestDTO>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            requests.Add(ReadRequest(reader));
        }

        return requests;
    }

    public async Task<long> CreateAsync(
        string queue,
        CreateWorkRequestDTO request,
        long userId,
        CancellationToken cancellationToken)
    {
        var (table, nameColumn) = GetTable(queue);
        using var connection = await _database.OpenPortalConnectionAsync(
            request.PortalId, cancellationToken);
        if (!await PatientExistsAsync(connection, request, cancellationToken))
        {
            throw new ArgumentException("The selected patient is not active in this portal.", nameof(request));
        }
        if (request.ProviderId.HasValue
            && !await ProviderExistsAsync(connection, request, cancellationToken))
        {
            throw new ArgumentException("The selected provider is not active in this portal.", nameof(request));
        }

        using var command = connection.CreateCommand();
        command.CommandText = $"""
            INSERT INTO {table}
                (portal_id, facility_id, patient_id, provider_id, {nameColumn},
                 details, requested_by_user_id)
            VALUES
                (@portalId, @facilityId, @patientId, @providerId, @requestName,
                 @details, @userId);
            """;
        command.Parameters.AddWithValue("@portalId", request.PortalId);
        command.Parameters.AddWithValue("@facilityId", request.FacilityId);
        command.Parameters.AddWithValue("@patientId", request.PatientId);
        command.Parameters.AddWithValue(
            "@providerId", request.ProviderId.HasValue ? request.ProviderId.Value : DBNull.Value);
        command.Parameters.AddWithValue("@requestName", request.RequestName.Trim());
        command.Parameters.AddWithValue(
            "@details", string.IsNullOrWhiteSpace(request.Details) ? DBNull.Value : request.Details.Trim());
        command.Parameters.AddWithValue("@userId", userId);
        await command.ExecuteNonQueryAsync(cancellationToken);
        return command.LastInsertedId;
    }

    public async Task<WorkRequestDTO?> UpdateStatusAsync(
        string queue,
        long requestId,
        long portalId,
        long facilityId,
        string status,
        long userId,
        CancellationToken cancellationToken)
    {
        var (table, _) = GetTable(queue);
        using var connection = await _database.OpenPortalConnectionAsync(portalId, cancellationToken);
        using (var command = connection.CreateCommand())
        {
            command.CommandText = status == "completed"
                ? $"""
                    UPDATE {table}
                    SET status = 'Completed',
                        processed_by_user_id = @userId,
                        processed_on = CURRENT_TIMESTAMP
                    WHERE request_id = @requestId
                      AND portal_id = @portalId
                      AND facility_id = @facilityId
                      AND status = 'Approved';
                    """
                : $"""
                    UPDATE {table}
                    SET status = @status,
                        processed_by_user_id = @userId,
                        processed_on = CURRENT_TIMESTAMP
                    WHERE request_id = @requestId
                      AND portal_id = @portalId
                      AND facility_id = @facilityId
                      AND status = 'Requested';
                    """;
            command.Parameters.AddWithValue("@requestId", requestId);
            command.Parameters.AddWithValue("@portalId", portalId);
            command.Parameters.AddWithValue("@facilityId", facilityId);
            command.Parameters.AddWithValue("@userId", userId);
            if (status != "completed")
            {
                command.Parameters.AddWithValue(
                    "@status", status == "approved" ? "Approved" : "Rejected");
            }

            if (await command.ExecuteNonQueryAsync(cancellationToken) == 0)
            {
                return null;
            }
        }

        using var readCommand = connection.CreateCommand();
        var (readTable, nameColumn) = GetTable(queue);
        readCommand.CommandText = $"""
            SELECT request.request_id, request.portal_id, request.facility_id,
                   request.patient_id,
                   CONCAT_WS(' ', patient.first_name, patient.last_name) AS patient_name,
                   request.provider_id,
                   CONCAT_WS(' ', provider.first_name, provider.last_name) AS provider_name,
                   request.{nameColumn} AS request_name, request.details, request.status,
                   request.requested_by_user_id, request.processed_by_user_id,
                   request.created_on, request.processed_on
            FROM {readTable} AS request
            LEFT JOIN patients AS patient
                ON patient.patient_id = request.patient_id
                AND patient.portal_id = request.portal_id
            LEFT JOIN providers AS provider
                ON provider.provider_id = request.provider_id
                AND provider.portal_id = request.portal_id
            WHERE request.request_id = @requestId
              AND request.portal_id = @portalId
              AND request.facility_id = @facilityId
            LIMIT 1;
            """;
        readCommand.Parameters.AddWithValue("@requestId", requestId);
        readCommand.Parameters.AddWithValue("@portalId", portalId);
        readCommand.Parameters.AddWithValue("@facilityId", facilityId);
        await using var reader = await readCommand.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? ReadRequest(reader) : null;
    }

    private static async Task<bool> PatientExistsAsync(
        MySql.Data.MySqlClient.MySqlConnection connection,
        CreateWorkRequestDTO request,
        CancellationToken cancellationToken)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT EXISTS(
                SELECT 1
                FROM patients
                WHERE patient_id = @patientId
                  AND portal_id = @portalId
                  AND is_active = 1
            );
            """;
        command.Parameters.AddWithValue("@patientId", request.PatientId);
        command.Parameters.AddWithValue("@portalId", request.PortalId);
        return Convert.ToBoolean(await command.ExecuteScalarAsync(cancellationToken));
    }

    private static async Task<bool> ProviderExistsAsync(
        MySql.Data.MySqlClient.MySqlConnection connection,
        CreateWorkRequestDTO request,
        CancellationToken cancellationToken)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT EXISTS(
                SELECT 1
                FROM providers
                WHERE provider_id = @providerId
                  AND portal_id = @portalId
                  AND is_active = 1
            );
            """;
        command.Parameters.AddWithValue("@providerId", request.ProviderId!.Value);
        command.Parameters.AddWithValue("@portalId", request.PortalId);
        return Convert.ToBoolean(await command.ExecuteScalarAsync(cancellationToken));
    }

    private static WorkRequestDTO ReadRequest(DbDataReader reader)
        => new()
        {
            RequestId = reader.GetInt64(reader.GetOrdinal("request_id")),
            PortalId = reader.GetInt64(reader.GetOrdinal("portal_id")),
            FacilityId = reader.GetInt64(reader.GetOrdinal("facility_id")),
            PatientId = reader.GetInt64(reader.GetOrdinal("patient_id")),
            PatientName = reader.IsDBNull(reader.GetOrdinal("patient_name"))
                ? string.Empty
                : reader.GetString(reader.GetOrdinal("patient_name")),
            ProviderId = ReadNullableInt64(reader, "provider_id"),
            ProviderName = reader.IsDBNull(reader.GetOrdinal("provider_name"))
                ? null
                : reader.GetString(reader.GetOrdinal("provider_name")),
            RequestName = reader.GetString(reader.GetOrdinal("request_name")),
            Details = reader.IsDBNull(reader.GetOrdinal("details"))
                ? null
                : reader.GetString(reader.GetOrdinal("details")),
            Status = reader.GetString(reader.GetOrdinal("status")),
            RequestedByUserId = reader.GetInt64(reader.GetOrdinal("requested_by_user_id")),
            ProcessedByUserId = ReadNullableInt64(reader, "processed_by_user_id"),
            CreatedOn = reader.GetDateTime(reader.GetOrdinal("created_on")),
            ProcessedOn = reader.IsDBNull(reader.GetOrdinal("processed_on"))
                ? null
                : reader.GetDateTime(reader.GetOrdinal("processed_on"))
        };

    private static long? ReadNullableInt64(DbDataReader reader, string columnName)
    {
        var ordinal = reader.GetOrdinal(columnName);
        return reader.IsDBNull(ordinal) ? null : reader.GetInt64(ordinal);
    }

    private static (string Table, string NameColumn) GetTable(string queue)
        => queue.ToLowerInvariant() switch
        {
            "pharmacy" => ("pharmacy_requests", "medication_name"),
            "laboratory" => ("laboratory_requests", "test_name"),
            _ => throw new ArgumentException("The requested work queue is not supported.", nameof(queue))
        };
}
