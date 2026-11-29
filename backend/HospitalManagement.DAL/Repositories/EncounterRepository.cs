using System.Data.Common;
using HospitalManagement.DAL.Database;
using HospitalManagement.DAL.Interfaces;
using HospitalManagement.DTO.Common;
using HospitalManagement.DTO.Encounter;
using MySql.Data.MySqlClient;

namespace HospitalManagement.DAL.Repositories;

public sealed class EncounterRepository : IEncounterRepository
{
    private const string EncounterSelectColumns = """
        SELECT e.encounter_id, e.portal_id, e.facility_id, e.patient_id,
               CONCAT_WS(' ', p.first_name, p.last_name) AS patient_name,
               e.provider_id,
               CONCAT_WS(' ', pr.first_name, pr.last_name) AS provider_name,
               e.appointment_id, a.appointment_date AS linked_appointment_date,
               e.encounter_date, e.chief_complaint, e.diagnosis, e.clinical_notes,
               e.status, e.created_on, e.updated_on
        """;

    private const string EncounterFromSql = """
        FROM encounters e
        INNER JOIN patients p
            ON p.patient_id = e.patient_id
            AND p.portal_id = e.portal_id
            AND p.facility_id = e.facility_id
        INNER JOIN providers pr
            ON pr.provider_id = e.provider_id
            AND pr.portal_id = e.portal_id
            AND pr.facility_id = e.facility_id
        LEFT JOIN appointments a
            ON a.appointment_id = e.appointment_id
            AND a.portal_id = e.portal_id
            AND a.facility_id = e.facility_id
        """;

    private readonly AdminDbContext _database;

    public EncounterRepository(AdminDbContext database)
    {
        _database = database;
    }

    public async Task<ApiResponse<EncounterListResponseDTO>> GetEncountersAsync(
        EncounterListRequestDTO request,
        CancellationToken cancellationToken)
    {
        var facilityName = await GetFacilityNameAsync(
            request.PortalId, request.FacilityId, cancellationToken);
        if (facilityName is null)
        {
            return ApiResponse<EncounterListResponseDTO>.Fail(
                "The selected facility could not be found.");
        }

        var pageNumber = Math.Max(1, request.PageNumber);
        var pageSize = Math.Clamp(request.PageSize, 1, 100);
        var searchTerm = string.IsNullOrWhiteSpace(request.SearchTerm)
            ? null
            : request.SearchTerm.Trim();
        var filter = BuildFilter(request.PatientId.HasValue, searchTerm is not null);
        using var connection = await _database.OpenPortalConnectionAsync(
            request.PortalId, cancellationToken);

        using var countCommand = connection.CreateCommand();
        countCommand.CommandText = "SELECT COUNT(*)\n"
            + EncounterFromSql + "\n" + filter + ";";
        AddListParameters(countCommand, request, searchTerm);
        var totalCount = Convert.ToInt32(
            await countCommand.ExecuteScalarAsync(cancellationToken));

        using var command = connection.CreateCommand();
        command.CommandText = EncounterSelectColumns + "\n"
            + EncounterFromSql + "\n" + filter
            + "\nORDER BY e.encounter_date DESC, e.encounter_id DESC"
            + "\nLIMIT @pageSize OFFSET @offset;";
        AddListParameters(command, request, searchTerm);
        command.Parameters.AddWithValue("@pageSize", pageSize);
        command.Parameters.AddWithValue("@offset", (pageNumber - 1) * pageSize);

        var encounters = new List<EncounterDTO>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            encounters.Add(ReadEncounter(reader, facilityName));
        }

        return ApiResponse<EncounterListResponseDTO>.Ok(new EncounterListResponseDTO(
            encounters, totalCount, pageNumber, pageSize));
    }

    public async Task<ApiResponse<EncounterDTO>> GetEncounterByIdAsync(
        long encounterId,
        long portalId,
        long facilityId,
        CancellationToken cancellationToken)
    {
        var facilityName = await GetFacilityNameAsync(portalId, facilityId, cancellationToken);
        if (facilityName is null)
        {
            return ApiResponse<EncounterDTO>.Fail(
                "The selected facility could not be found.");
        }

        using var connection = await _database.OpenPortalConnectionAsync(
            portalId, cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText = EncounterSelectColumns + "\n" + EncounterFromSql + "\n" + """
            WHERE e.encounter_id = @encounterId
              AND e.portal_id = @portalId
              AND e.facility_id = @facilityId
            LIMIT 1;
            """;
        command.Parameters.AddWithValue("@encounterId", encounterId);
        AddScopeParameters(command, portalId, facilityId);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return ApiResponse<EncounterDTO>.Fail("Encounter not found.");
        }

        return ApiResponse<EncounterDTO>.Ok(ReadEncounter(reader, facilityName));
    }

    public async Task<ApiResponse<EncounterDTO>> CreateEncounterAsync(
        EncounterWriteRequestDTO request,
        CancellationToken cancellationToken)
    {
        var validationError = ValidateWriteRequest(request);
        if (validationError is not null)
        {
            return ApiResponse<EncounterDTO>.Fail(validationError);
        }
        if (await GetFacilityNameAsync(
                request.PortalId, request.FacilityId, cancellationToken) is null)
        {
            return ApiResponse<EncounterDTO>.Fail(
                "The selected facility could not be found.");
        }

        using var connection = await _database.OpenPortalConnectionAsync(
            request.PortalId, cancellationToken);
        var referenceError = await ValidateReferencesAsync(
            connection, request, null, null, null, cancellationToken);
        if (referenceError is not null)
        {
            return ApiResponse<EncounterDTO>.Fail(referenceError);
        }

        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO encounters
                (portal_id, facility_id, patient_id, provider_id, appointment_id,
                 encounter_date, chief_complaint, diagnosis, clinical_notes, status)
            VALUES
                (@portalId, @facilityId, @patientId, @providerId, @appointmentId,
                 @encounterDate, @chiefComplaint, @diagnosis, @clinicalNotes, @status);
            """;
        AddWriteParameters(command, request);
        await command.ExecuteNonQueryAsync(cancellationToken);

        var created = await GetEncounterByIdAsync(
            command.LastInsertedId, request.PortalId, request.FacilityId, cancellationToken);
        return created.Success && created.Data is not null
            ? ApiResponse<EncounterDTO>.Ok(created.Data, "Encounter created successfully.")
            : ApiResponse<EncounterDTO>.Fail(
                "The encounter was created but could not be loaded.");
    }

    public async Task<ApiResponse<EncounterDTO>> UpdateEncounterAsync(
        long encounterId,
        EncounterWriteRequestDTO request,
        CancellationToken cancellationToken)
    {
        var validationError = ValidateWriteRequest(request);
        if (validationError is not null)
        {
            return ApiResponse<EncounterDTO>.Fail(validationError);
        }

        var existing = await GetEncounterByIdAsync(
            encounterId, request.PortalId, request.FacilityId, cancellationToken);
        if (!existing.Success || existing.Data is null)
        {
            return existing;
        }
        if (string.Equals(existing.Data.Status, "Voided", StringComparison.OrdinalIgnoreCase))
        {
            return ApiResponse<EncounterDTO>.Fail("A voided encounter cannot be edited.");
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
            return ApiResponse<EncounterDTO>.Fail(referenceError);
        }

        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE encounters
            SET patient_id = @patientId,
                provider_id = @providerId,
                appointment_id = @appointmentId,
                encounter_date = @encounterDate,
                chief_complaint = @chiefComplaint,
                diagnosis = @diagnosis,
                clinical_notes = @clinicalNotes,
                status = @status,
                updated_on = CURRENT_TIMESTAMP
            WHERE encounter_id = @encounterId
              AND portal_id = @portalId
              AND facility_id = @facilityId;
            """;
        AddWriteParameters(command, request);
        command.Parameters.AddWithValue("@encounterId", encounterId);
        await command.ExecuteNonQueryAsync(cancellationToken);

        var updated = await GetEncounterByIdAsync(
            encounterId, request.PortalId, request.FacilityId, cancellationToken);
        return updated.Success && updated.Data is not null
            ? ApiResponse<EncounterDTO>.Ok(updated.Data, "Encounter updated successfully.")
            : ApiResponse<EncounterDTO>.Fail(
                "The encounter could not be found after updating.");
    }

    public async Task<ApiResponse<EncounterDTO>> VoidEncounterAsync(
        long encounterId,
        long portalId,
        long facilityId,
        CancellationToken cancellationToken)
    {
        var existing = await GetEncounterByIdAsync(
            encounterId, portalId, facilityId, cancellationToken);
        if (!existing.Success || existing.Data is null)
        {
            return existing;
        }
        if (string.Equals(existing.Data.Status, "Voided", StringComparison.OrdinalIgnoreCase))
        {
            return ApiResponse<EncounterDTO>.Ok(
                existing.Data, "Encounter is already voided.");
        }

        using var connection = await _database.OpenPortalConnectionAsync(
            portalId, cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE encounters
            SET status = 'Voided', updated_on = CURRENT_TIMESTAMP
            WHERE encounter_id = @encounterId
              AND portal_id = @portalId
              AND facility_id = @facilityId
              AND status <> 'Voided';
            """;
        command.Parameters.AddWithValue("@encounterId", encounterId);
        AddScopeParameters(command, portalId, facilityId);
        await command.ExecuteNonQueryAsync(cancellationToken);

        var voided = await GetEncounterByIdAsync(
            encounterId, portalId, facilityId, cancellationToken);
        return voided.Success && voided.Data is not null
            ? ApiResponse<EncounterDTO>.Ok(voided.Data, "Encounter voided successfully.")
            : ApiResponse<EncounterDTO>.Fail("The encounter could not be voided.");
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
        EncounterWriteRequestDTO request,
        long? existingPatientId,
        long? existingProviderId,
        long? existingAppointmentId,
        CancellationToken cancellationToken)
    {
        var linkedAppointmentCondition = request.AppointmentId.HasValue
            ? """
                EXISTS(
                    SELECT 1 FROM appointments linked
                    WHERE linked.appointment_id = @appointmentId
                      AND linked.portal_id = @portalId
                      AND linked.facility_id = @facilityId
                      AND linked.patient_id = @patientId
                      AND linked.provider_id = @providerId
                )
                """
            : null;
        var patientActiveConditions = new List<string> { "is_active = 1" };
        var providerActiveConditions = new List<string> { "is_active = 1" };
        if (existingPatientId.HasValue)
        {
            patientActiveConditions.Add("patient_id = @existingPatientId");
        }
        if (existingProviderId.HasValue)
        {
            providerActiveConditions.Add("provider_id = @existingProviderId");
        }
        if (linkedAppointmentCondition is not null)
        {
            patientActiveConditions.Add(linkedAppointmentCondition);
            providerActiveConditions.Add(linkedAppointmentCondition);
        }
        var patientActiveCondition = $"({string.Join(" OR ", patientActiveConditions)})";
        var providerActiveCondition = $"({string.Join(" OR ", providerActiveConditions)})";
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
            throw new InvalidOperationException("Encounter references could not be validated.");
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
            return "Select an appointment for the selected patient and facility.";
        }

        return null;
    }

    private static string? ValidateWriteRequest(EncounterWriteRequestDTO request)
    {
        if (request.EncounterDate == default)
        {
            return "An encounter date and time is required.";
        }
        if (string.Equals(request.Status.Trim(), "Voided", StringComparison.OrdinalIgnoreCase))
        {
            return "Use the void action to preserve encounter history.";
        }

        return null;
    }

    private static string BuildFilter(bool hasPatientId, bool hasSearchTerm)
    {
        var filter = """
            WHERE e.portal_id = @portalId
              AND e.facility_id = @facilityId
            """;
        if (hasPatientId)
        {
            filter += "\n  AND e.patient_id = @patientId";
        }
        if (hasSearchTerm)
        {
            filter += "\n" + """
                AND (
                    CAST(e.encounter_id AS CHAR) LIKE CONCAT('%', @searchTerm, '%')
                    OR CAST(e.appointment_id AS CHAR) LIKE CONCAT('%', @searchTerm, '%')
                    OR p.medical_record_number LIKE CONCAT('%', @searchTerm, '%')
                    OR p.first_name LIKE CONCAT('%', @searchTerm, '%')
                    OR p.last_name LIKE CONCAT('%', @searchTerm, '%')
                    OR pr.first_name LIKE CONCAT('%', @searchTerm, '%')
                    OR pr.last_name LIKE CONCAT('%', @searchTerm, '%')
                    OR e.chief_complaint LIKE CONCAT('%', @searchTerm, '%')
                    OR e.diagnosis LIKE CONCAT('%', @searchTerm, '%')
                    OR e.clinical_notes LIKE CONCAT('%', @searchTerm, '%')
                    OR e.status LIKE CONCAT('%', @searchTerm, '%')
                )
                """;
        }

        return filter;
    }

    private static void AddListParameters(
        MySqlCommand command,
        EncounterListRequestDTO request,
        string? searchTerm)
    {
        AddScopeParameters(command, request.PortalId, request.FacilityId);
        if (request.PatientId.HasValue)
        {
            command.Parameters.AddWithValue("@patientId", request.PatientId.Value);
        }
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
        EncounterWriteRequestDTO request)
    {
        command.Parameters.AddWithValue("@portalId", request.PortalId);
        command.Parameters.AddWithValue("@facilityId", request.FacilityId);
        command.Parameters.AddWithValue("@patientId", request.PatientId);
        command.Parameters.AddWithValue("@providerId", request.ProviderId);
        command.Parameters.AddWithValue(
            "@appointmentId",
            request.AppointmentId.HasValue ? request.AppointmentId.Value : DBNull.Value);
        command.Parameters.AddWithValue("@encounterDate", request.EncounterDate);
        command.Parameters.AddWithValue("@chiefComplaint", request.ChiefComplaint.Trim());
        command.Parameters.AddWithValue("@diagnosis", OptionalValue(request.Diagnosis));
        command.Parameters.AddWithValue("@clinicalNotes", OptionalValue(request.ClinicalNotes));
        command.Parameters.AddWithValue("@status", request.Status.Trim());
    }

    private static object OptionalValue(string? value)
        => string.IsNullOrWhiteSpace(value) ? DBNull.Value : value.Trim();

    private static EncounterDTO ReadEncounter(DbDataReader reader, string facilityName)
        => new()
        {
            EncounterId = reader.GetInt64(reader.GetOrdinal("encounter_id")),
            PortalId = reader.GetInt64(reader.GetOrdinal("portal_id")),
            FacilityId = reader.GetInt64(reader.GetOrdinal("facility_id")),
            FacilityName = facilityName,
            PatientId = reader.GetInt64(reader.GetOrdinal("patient_id")),
            PatientName = ReadNullableString(reader, "patient_name"),
            ProviderId = reader.GetInt64(reader.GetOrdinal("provider_id")),
            ProviderName = ReadNullableString(reader, "provider_name"),
            AppointmentId = ReadNullableInt64(reader, "appointment_id"),
            AppointmentDate = ReadNullableDate(reader, "linked_appointment_date"),
            EncounterDate = reader.GetDateTime(reader.GetOrdinal("encounter_date")),
            ChiefComplaint = ReadNullableString(reader, "chief_complaint"),
            Diagnosis = ReadNullableString(reader, "diagnosis"),
            ClinicalNotes = ReadNullableString(reader, "clinical_notes"),
            Status = reader.GetString(reader.GetOrdinal("status")),
            CreatedOn = reader.GetDateTime(reader.GetOrdinal("created_on")),
            UpdatedOn = ReadNullableDate(reader, "updated_on")
        };

    private static long? ReadNullableInt64(DbDataReader reader, string columnName)
    {
        var ordinal = reader.GetOrdinal(columnName);
        return reader.IsDBNull(ordinal) ? null : reader.GetInt64(ordinal);
    }

    private static DateTime? ReadNullableDate(DbDataReader reader, string columnName)
    {
        var ordinal = reader.GetOrdinal(columnName);
        return reader.IsDBNull(ordinal) ? null : reader.GetDateTime(ordinal);
    }

    private static string ReadNullableString(DbDataReader reader, string columnName)
    {
        var ordinal = reader.GetOrdinal(columnName);
        return reader.IsDBNull(ordinal) ? string.Empty : reader.GetString(ordinal);
    }
}
