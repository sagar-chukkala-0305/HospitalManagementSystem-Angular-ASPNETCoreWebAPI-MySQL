using System.Data.Common;
using HospitalManagement.DAL.Database;
using HospitalManagement.DAL.Interfaces;
using HospitalManagement.DTO.Common;
using HospitalManagement.DTO.Laboratory;
using MySql.Data.MySqlClient;

namespace HospitalManagement.DAL.Repositories;

public sealed class LaboratoryRepository : ILaboratoryRepository
{
    private const string SelectColumns = """
        SELECT l.lab_id, l.portal_id, l.facility_id, l.patient_id,
               CONCAT_WS(' ', p.first_name, p.last_name) AS patient_name,
               p.medical_record_number,
               l.provider_id,
               CONCAT_WS(' ', pr.first_name, pr.last_name) AS provider_name,
               l.appointment_id, a.appointment_date,
               l.lab_name, l.order_date, l.result_date, l.result_value,
               l.units, l.reference_range, l.status, l.notes, l.created_on, l.updated_on
        """;

    private const string FromSql = """
        FROM labs l
        INNER JOIN patients p
            ON p.patient_id = l.patient_id
            AND p.portal_id = l.portal_id
            AND p.facility_id = l.facility_id
        LEFT JOIN providers pr
            ON pr.provider_id = l.provider_id
            AND pr.portal_id = l.portal_id
            AND pr.facility_id = l.facility_id
        LEFT JOIN appointments a
            ON a.appointment_id = l.appointment_id
            AND a.portal_id = l.portal_id
            AND a.facility_id = l.facility_id
        """;

    private static readonly HashSet<string> AllowedStatuses =
        new(StringComparer.OrdinalIgnoreCase)
        {
            "Ordered",
            "Collected",
            "Completed"
        };

    private readonly AdminDbContext _database;

    public LaboratoryRepository(AdminDbContext database)
    {
        _database = database;
    }

    public async Task<ApiResponse<LaboratoryListResponseDTO>> GetLaboratoriesAsync(
        LaboratoryListRequestDTO request,
        CancellationToken cancellationToken)
    {
        var facilityName = await GetFacilityNameAsync(
            request.PortalId, request.FacilityId, cancellationToken);
        if (facilityName is null)
        {
            return ApiResponse<LaboratoryListResponseDTO>.Fail(
                "The selected facility could not be found.");
        }

        var pageNumber = Math.Max(1, request.PageNumber);
        var pageSize = Math.Clamp(request.PageSize, 1, 100);
        var searchTerm = string.IsNullOrWhiteSpace(request.SearchTerm)
            ? null
            : request.SearchTerm.Trim();
        var filter = BuildFilter(searchTerm is not null);
        using var connection = await _database.OpenPortalConnectionAsync(
            request.PortalId, cancellationToken);

        using var countCommand = connection.CreateCommand();
        countCommand.CommandText = "SELECT COUNT(*)\n" + FromSql + "\n" + filter + ";";
        AddListParameters(countCommand, request, searchTerm);
        var totalCount = Convert.ToInt32(
            await countCommand.ExecuteScalarAsync(cancellationToken));

        using var command = connection.CreateCommand();
        command.CommandText = SelectColumns + "\n" + FromSql + "\n" + filter
            + "\nORDER BY l.order_date DESC, l.lab_id DESC"
            + "\nLIMIT @pageSize OFFSET @offset;";
        AddListParameters(command, request, searchTerm);
        command.Parameters.AddWithValue("@pageSize", pageSize);
        command.Parameters.AddWithValue("@offset", (pageNumber - 1) * pageSize);

        var items = new List<LaboratoryDTO>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            items.Add(ReadLaboratory(reader, facilityName));
        }

        return ApiResponse<LaboratoryListResponseDTO>.Ok(
            new LaboratoryListResponseDTO(items, totalCount, pageNumber, pageSize));
    }

    public async Task<ApiResponse<LaboratoryDTO>> GetLaboratoryByIdAsync(
        long labId,
        long portalId,
        long facilityId,
        CancellationToken cancellationToken)
    {
        var facilityName = await GetFacilityNameAsync(portalId, facilityId, cancellationToken);
        if (facilityName is null)
        {
            return ApiResponse<LaboratoryDTO>.Fail("The selected facility could not be found.");
        }

        using var connection = await _database.OpenPortalConnectionAsync(portalId, cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText = SelectColumns + "\n" + FromSql + "\n" + """
            WHERE l.lab_id = @labId
              AND l.portal_id = @portalId
              AND l.facility_id = @facilityId
            LIMIT 1;
            """;
        AddScopeParameters(command, portalId, facilityId);
        command.Parameters.AddWithValue("@labId", labId);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken)
            ? ApiResponse<LaboratoryDTO>.Ok(ReadLaboratory(reader, facilityName))
            : ApiResponse<LaboratoryDTO>.Fail("Laboratory record not found.");
    }

    public async Task<ApiResponse<LaboratoryOptionsDTO>> GetOptionsAsync(
        long portalId,
        long facilityId,
        CancellationToken cancellationToken)
    {
        if (await GetFacilityNameAsync(portalId, facilityId, cancellationToken) is null)
        {
            return ApiResponse<LaboratoryOptionsDTO>.Fail(
                "The selected facility could not be found.");
        }

        using var connection = await _database.OpenPortalConnectionAsync(portalId, cancellationToken);
        var patients = new List<LaboratorySelectOptionDTO>();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                SELECT patient_id, medical_record_number,
                       CONCAT_WS(' ', first_name, last_name) AS patient_name
                FROM patients
                WHERE portal_id = @portalId
                  AND facility_id = @facilityId
                  AND is_active = 1
                ORDER BY last_name, first_name, patient_id;
                """;
            AddScopeParameters(command, portalId, facilityId);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                patients.Add(new LaboratorySelectOptionDTO(
                    reader.GetInt64(reader.GetOrdinal("patient_id")),
                    $"{reader.GetString(reader.GetOrdinal("medical_record_number"))} — " +
                    reader.GetString(reader.GetOrdinal("patient_name"))));
            }
        }

        var providers = new List<LaboratorySelectOptionDTO>();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                SELECT provider_id, CONCAT_WS(' ', first_name, last_name) AS provider_name,
                       specialty
                FROM providers
                WHERE portal_id = @portalId
                  AND facility_id = @facilityId
                  AND is_active = 1
                ORDER BY last_name, first_name, provider_id;
                """;
            AddScopeParameters(command, portalId, facilityId);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                var name = reader.GetString(reader.GetOrdinal("provider_name"));
                var specialtyOrdinal = reader.GetOrdinal("specialty");
                var specialty = reader.IsDBNull(specialtyOrdinal)
                    ? null
                    : reader.GetString(specialtyOrdinal);
                providers.Add(new LaboratorySelectOptionDTO(
                    reader.GetInt64(reader.GetOrdinal("provider_id")),
                    string.IsNullOrWhiteSpace(specialty) ? name : $"{name} — {specialty}"));
            }
        }

        var appointments = new List<LaboratorySelectOptionDTO>();
        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                SELECT a.appointment_id, a.patient_id, a.provider_id, a.appointment_date,
                       a.status,
                       CONCAT_WS(' ', p.first_name, p.last_name) AS patient_name,
                       CONCAT_WS(' ', pr.first_name, pr.last_name) AS provider_name
                FROM appointments a
                INNER JOIN patients p
                    ON p.patient_id = a.patient_id
                    AND p.portal_id = a.portal_id
                    AND p.facility_id = a.facility_id
                INNER JOIN providers pr
                    ON pr.provider_id = a.provider_id
                    AND pr.portal_id = a.portal_id
                    AND pr.facility_id = a.facility_id
                WHERE a.portal_id = @portalId
                  AND a.facility_id = @facilityId
                  AND a.status <> 'Cancelled'
                ORDER BY a.appointment_date DESC, a.appointment_id DESC;
                """;
            AddScopeParameters(command, portalId, facilityId);
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                var appointmentId = reader.GetInt64(reader.GetOrdinal("appointment_id"));
                var appointmentDate = reader.GetDateTime(reader.GetOrdinal("appointment_date"));
                var patientId = reader.GetInt64(reader.GetOrdinal("patient_id"));
                var providerId = reader.GetInt64(reader.GetOrdinal("provider_id"));
                var label = $"APT-{appointmentId} — {appointmentDate:yyyy-MM-dd HH:mm} — " +
                    $"{reader.GetString(reader.GetOrdinal("patient_name"))} / " +
                    reader.GetString(reader.GetOrdinal("provider_name"));
                appointments.Add(new LaboratorySelectOptionDTO(
                    appointmentId, label, patientId, providerId, appointmentDate));
            }
        }

        return ApiResponse<LaboratoryOptionsDTO>.Ok(
            new LaboratoryOptionsDTO(patients, providers, appointments));
    }

    public async Task<ApiResponse<LaboratoryDTO>> CreateLaboratoryAsync(
        LaboratoryWriteRequestDTO request,
        CancellationToken cancellationToken)
    {
        var validationError = ValidateWriteRequest(request);
        if (validationError is not null)
        {
            return ApiResponse<LaboratoryDTO>.Fail(validationError);
        }

        var facilityName = await GetFacilityNameAsync(
            request.PortalId, request.FacilityId, cancellationToken);
        if (facilityName is null)
        {
            return ApiResponse<LaboratoryDTO>.Fail("The selected facility could not be found.");
        }

        using var connection = await _database.OpenPortalConnectionAsync(
            request.PortalId, cancellationToken);
        var referenceError = await ValidateReferencesAsync(
            connection, request, null, null, null, cancellationToken);
        if (referenceError is not null)
        {
            return ApiResponse<LaboratoryDTO>.Fail(referenceError);
        }

        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO labs
                (portal_id, facility_id, patient_id, provider_id, appointment_id,
                 lab_name, order_date, result_date, result_value, units, reference_range,
                 status, notes)
            VALUES
                (@portalId, @facilityId, @patientId, @providerId, @appointmentId,
                 @labName, @orderDate, @resultDate, @resultValue, @units, @referenceRange,
                 @status, @notes);
            """;
        AddWriteParameters(command, request);
        await command.ExecuteNonQueryAsync(cancellationToken);

        var created = await GetLaboratoryByIdAsync(
            command.LastInsertedId, request.PortalId, request.FacilityId, cancellationToken);
        return created.Success && created.Data is not null
            ? ApiResponse<LaboratoryDTO>.Ok(created.Data, "Laboratory order created successfully.")
            : ApiResponse<LaboratoryDTO>.Fail(
                "The laboratory order was created but could not be loaded.");
    }

    public async Task<ApiResponse<LaboratoryDTO>> UpdateLaboratoryAsync(
        long labId,
        LaboratoryWriteRequestDTO request,
        CancellationToken cancellationToken)
    {
        var validationError = ValidateWriteRequest(request);
        if (validationError is not null)
        {
            return ApiResponse<LaboratoryDTO>.Fail(validationError);
        }

        var existing = await GetLaboratoryByIdAsync(
            labId, request.PortalId, request.FacilityId, cancellationToken);
        if (!existing.Success || existing.Data is null)
        {
            return existing;
        }
        if (string.Equals(existing.Data.Status, "Cancelled", StringComparison.OrdinalIgnoreCase))
        {
            return ApiResponse<LaboratoryDTO>.Fail("Cancelled laboratory orders cannot be edited.");
        }

        using var connection = await _database.OpenPortalConnectionAsync(
            request.PortalId, cancellationToken);
        var referenceError = await ValidateReferencesAsync(
            connection,
            request,
            existing.Data.PatientId,
            existing.Data.ProviderId,
            existing.Data.AppointmentId,
            cancellationToken);
        if (referenceError is not null)
        {
            return ApiResponse<LaboratoryDTO>.Fail(referenceError);
        }

        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE labs
            SET patient_id = @patientId,
                provider_id = @providerId,
                appointment_id = @appointmentId,
                lab_name = @labName,
                order_date = @orderDate,
                result_date = @resultDate,
                result_value = @resultValue,
                units = @units,
                reference_range = @referenceRange,
                status = @status,
                notes = @notes,
                updated_on = CURRENT_TIMESTAMP
            WHERE lab_id = @labId
              AND portal_id = @portalId
              AND facility_id = @facilityId;
            """;
        AddWriteParameters(command, request);
        command.Parameters.AddWithValue("@labId", labId);
        await command.ExecuteNonQueryAsync(cancellationToken);

        var updated = await GetLaboratoryByIdAsync(
            labId, request.PortalId, request.FacilityId, cancellationToken);
        return updated.Success && updated.Data is not null
            ? ApiResponse<LaboratoryDTO>.Ok(updated.Data, "Laboratory order updated successfully.")
            : ApiResponse<LaboratoryDTO>.Fail(
                "The laboratory order was updated but could not be loaded.");
    }

    public async Task<ApiResponse<LaboratoryDTO>> CancelLaboratoryAsync(
        long labId,
        long portalId,
        long facilityId,
        CancellationToken cancellationToken)
    {
        var existing = await GetLaboratoryByIdAsync(
            labId, portalId, facilityId, cancellationToken);
        if (!existing.Success || existing.Data is null)
        {
            return existing;
        }
        if (string.Equals(existing.Data.Status, "Cancelled", StringComparison.OrdinalIgnoreCase))
        {
            return ApiResponse<LaboratoryDTO>.Ok(
                existing.Data, "Laboratory order is already cancelled.");
        }

        using var connection = await _database.OpenPortalConnectionAsync(portalId, cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE labs
            SET status = 'Cancelled',
                updated_on = CURRENT_TIMESTAMP
            WHERE lab_id = @labId
              AND portal_id = @portalId
              AND facility_id = @facilityId;
            """;
        command.Parameters.AddWithValue("@labId", labId);
        AddScopeParameters(command, portalId, facilityId);
        await command.ExecuteNonQueryAsync(cancellationToken);

        var cancelled = await GetLaboratoryByIdAsync(
            labId, portalId, facilityId, cancellationToken);
        return cancelled.Success && cancelled.Data is not null
            ? ApiResponse<LaboratoryDTO>.Ok(
                cancelled.Data, "Laboratory order cancelled; its clinical history was retained.")
            : ApiResponse<LaboratoryDTO>.Fail("The laboratory order could not be cancelled.");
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

    private static async Task<string?> ValidateReferencesAsync(
        MySqlConnection connection,
        LaboratoryWriteRequestDTO request,
        long? existingPatientId,
        long? existingProviderId,
        long? existingAppointmentId,
        CancellationToken cancellationToken)
    {
        var patientActiveCondition = existingPatientId.HasValue
            ? "(is_active = 1 OR patient_id = @existingPatientId)"
            : "is_active = 1";
        var providerActiveCondition = existingProviderId.HasValue
            ? "(is_active = 1 OR provider_id = @existingProviderId)"
            : "is_active = 1";
        var appointmentValidation = request.AppointmentId.HasValue
            ? $"""
                EXISTS(
                    SELECT 1 FROM appointments a
                    WHERE a.appointment_id = @appointmentId
                      AND a.portal_id = @portalId
                      AND a.facility_id = @facilityId
                      AND a.patient_id = @patientId
                      AND a.provider_id = @providerId
                      {(existingAppointmentId.HasValue
                          ? "AND (a.status <> 'Cancelled' OR a.appointment_id = @existingAppointmentId)"
                          : "AND a.status <> 'Cancelled'")}
                )
                """
            : "1";

        using var command = connection.CreateCommand();
        command.CommandText = $"""
            SELECT
                EXISTS(
                    SELECT 1 FROM patients
                    WHERE patient_id = @patientId
                      AND portal_id = @portalId
                      AND facility_id = @facilityId
                      AND {patientActiveCondition}
                ) AS valid_patient,
                EXISTS(
                    SELECT 1 FROM providers
                    WHERE provider_id = @providerId
                      AND portal_id = @portalId
                      AND facility_id = @facilityId
                      AND {providerActiveCondition}
                ) AS valid_provider,
                {appointmentValidation} AS valid_appointment;
            """;
        command.Parameters.AddWithValue("@patientId", request.PatientId);
        command.Parameters.AddWithValue("@providerId", request.ProviderId);
        command.Parameters.AddWithValue("@portalId", request.PortalId);
        command.Parameters.AddWithValue("@facilityId", request.FacilityId);
        if (request.AppointmentId.HasValue)
        {
            command.Parameters.AddWithValue("@appointmentId", request.AppointmentId.Value);
        }
        if (existingPatientId.HasValue)
        {
            command.Parameters.AddWithValue("@existingPatientId", existingPatientId.Value);
        }
        if (existingProviderId.HasValue)
        {
            command.Parameters.AddWithValue("@existingProviderId", existingProviderId.Value);
        }
        if (request.AppointmentId.HasValue && existingAppointmentId.HasValue)
        {
            command.Parameters.AddWithValue("@existingAppointmentId", existingAppointmentId.Value);
        }

        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            throw new InvalidOperationException("Laboratory references could not be validated.");
        }
        if (!reader.GetBoolean(reader.GetOrdinal("valid_patient")))
        {
            return "Select an active patient from the selected facility.";
        }
        if (!reader.GetBoolean(reader.GetOrdinal("valid_provider")))
        {
            return "Select an active provider from the selected facility.";
        }
        if (!reader.GetBoolean(reader.GetOrdinal("valid_appointment")))
        {
            return "Select an appointment for the selected patient and provider.";
        }

        return null;
    }

    private static string? ValidateWriteRequest(LaboratoryWriteRequestDTO request)
    {
        if (request.OrderDate == default)
        {
            return "An order date and time is required.";
        }
        if (request.ResultDate.HasValue && request.ResultDate.Value < request.OrderDate)
        {
            return "The result date cannot be earlier than the order date.";
        }
        if (string.IsNullOrWhiteSpace(request.LabName))
        {
            return "A laboratory test name is required.";
        }
        if (!AllowedStatuses.Contains(request.Status.Trim()))
        {
            return "Select Ordered, Collected, or Completed. Use the cancel action to preserve history.";
        }

        return null;
    }

    private static string BuildFilter(bool hasSearchTerm)
    {
        var filter = """
            WHERE l.portal_id = @portalId
              AND l.facility_id = @facilityId
            """;
        if (hasSearchTerm)
        {
            filter += "\n" + """
                AND (
                    CAST(l.lab_id AS CHAR) LIKE CONCAT('%', @searchTerm, '%')
                    OR CAST(l.appointment_id AS CHAR) LIKE CONCAT('%', @searchTerm, '%')
                    OR p.medical_record_number LIKE CONCAT('%', @searchTerm, '%')
                    OR p.first_name LIKE CONCAT('%', @searchTerm, '%')
                    OR p.last_name LIKE CONCAT('%', @searchTerm, '%')
                    OR pr.first_name LIKE CONCAT('%', @searchTerm, '%')
                    OR pr.last_name LIKE CONCAT('%', @searchTerm, '%')
                    OR l.lab_name LIKE CONCAT('%', @searchTerm, '%')
                    OR l.result_value LIKE CONCAT('%', @searchTerm, '%')
                    OR l.status LIKE CONCAT('%', @searchTerm, '%')
                )
                """;
        }

        return filter;
    }

    private static void AddListParameters(
        MySqlCommand command,
        LaboratoryListRequestDTO request,
        string? searchTerm)
    {
        AddScopeParameters(command, request.PortalId, request.FacilityId);
        if (searchTerm is not null)
        {
            command.Parameters.AddWithValue("@searchTerm", searchTerm);
        }
    }

    private static void AddScopeParameters(MySqlCommand command, long portalId, long facilityId)
    {
        command.Parameters.AddWithValue("@portalId", portalId);
        command.Parameters.AddWithValue("@facilityId", facilityId);
    }

    private static void AddWriteParameters(
        MySqlCommand command,
        LaboratoryWriteRequestDTO request)
    {
        AddScopeParameters(command, request.PortalId, request.FacilityId);
        command.Parameters.AddWithValue("@patientId", request.PatientId);
        command.Parameters.AddWithValue("@providerId", request.ProviderId);
        command.Parameters.AddWithValue(
            "@appointmentId",
            request.AppointmentId.HasValue ? request.AppointmentId.Value : DBNull.Value);
        command.Parameters.AddWithValue("@labName", request.LabName.Trim());
        command.Parameters.AddWithValue("@orderDate", request.OrderDate);
        command.Parameters.AddWithValue(
            "@resultDate", request.ResultDate.HasValue ? request.ResultDate.Value : DBNull.Value);
        command.Parameters.AddWithValue("@resultValue", OptionalValue(request.ResultValue));
        command.Parameters.AddWithValue("@units", OptionalValue(request.Units));
        command.Parameters.AddWithValue("@referenceRange", OptionalValue(request.ReferenceRange));
        command.Parameters.AddWithValue("@status", request.Status.Trim());
        command.Parameters.AddWithValue("@notes", OptionalValue(request.Notes));
    }

    private static object OptionalValue(string? value)
        => string.IsNullOrWhiteSpace(value) ? DBNull.Value : value.Trim();

    private static LaboratoryDTO ReadLaboratory(DbDataReader reader, string facilityName)
        => new(
            reader.GetInt64(reader.GetOrdinal("lab_id")),
            reader.GetInt64(reader.GetOrdinal("portal_id")),
            reader.GetInt64(reader.GetOrdinal("facility_id")),
            facilityName,
            reader.GetInt64(reader.GetOrdinal("patient_id")),
            reader.GetString(reader.GetOrdinal("patient_name")),
            ReadNullableInt64(reader, "provider_id"),
            ReadNullableString(reader, "provider_name"),
            ReadNullableInt64(reader, "appointment_id"),
            ReadNullableDate(reader, "appointment_date"),
            reader.GetString(reader.GetOrdinal("lab_name")),
            reader.GetDateTime(reader.GetOrdinal("order_date")),
            ReadNullableDate(reader, "result_date"),
            ReadNullableString(reader, "result_value"),
            ReadNullableString(reader, "units"),
            ReadNullableString(reader, "reference_range"),
            reader.GetString(reader.GetOrdinal("status")),
            ReadNullableString(reader, "notes"),
            reader.GetDateTime(reader.GetOrdinal("created_on")),
            ReadNullableDate(reader, "updated_on"));

    private static long? ReadNullableInt64(DbDataReader reader, string column)
    {
        var ordinal = reader.GetOrdinal(column);
        return reader.IsDBNull(ordinal) ? null : reader.GetInt64(ordinal);
    }

    private static DateTime? ReadNullableDate(DbDataReader reader, string column)
    {
        var ordinal = reader.GetOrdinal(column);
        return reader.IsDBNull(ordinal) ? null : reader.GetDateTime(ordinal);
    }

    private static string? ReadNullableString(DbDataReader reader, string column)
    {
        var ordinal = reader.GetOrdinal(column);
        return reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);
    }
}
