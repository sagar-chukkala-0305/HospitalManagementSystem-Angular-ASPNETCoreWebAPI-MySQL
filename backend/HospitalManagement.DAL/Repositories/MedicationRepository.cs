using System.Data.Common;
using HospitalManagement.DAL.Database;
using HospitalManagement.DAL.Interfaces;
using HospitalManagement.DTO.Common;
using HospitalManagement.DTO.Medication;

namespace HospitalManagement.DAL.Repositories;

public sealed class MedicationRepository : IMedicationRepository
{
    private const string MedicationSelect = """
        SELECT m.medication_id, m.portal_id, p.facility_id,
               m.patient_id, CONCAT_WS(' ', p.first_name, p.last_name) AS patient_name,
               m.provider_id, COALESCE(CONCAT_WS(' ', pr.first_name, pr.last_name), '') AS provider_name,
               m.medication_name, m.strength, m.dosage_form, m.dose, m.route, m.frequency,
               m.start_date, m.end_date, m.status, m.created_on
        FROM medications m
        INNER JOIN patients p
            ON p.patient_id = m.patient_id
            AND p.portal_id = m.portal_id
        LEFT JOIN providers pr
            ON pr.provider_id = m.provider_id
            AND pr.portal_id = m.portal_id
            AND pr.facility_id = p.facility_id
        """;

    private readonly AdminDbContext _database;

    public MedicationRepository(AdminDbContext database)
    {
        _database = database;
    }

    public async Task<List<MedicationDTO>> GetMedicationsAsync(
        long portalId,
        long facilityId,
        long? patientId,
        CancellationToken cancellationToken)
    {
        var facilityName = await GetFacilityNameAsync(portalId, facilityId, cancellationToken)
            ?? throw new KeyNotFoundException("The selected facility could not be found.");
        using var connection = await _database.OpenPortalConnectionAsync(portalId, cancellationToken);
        using var command = connection.CreateCommand();
        var patientFilter = patientId.HasValue
            ? " AND m.patient_id = @patientId"
            : string.Empty;
        command.CommandText = MedicationSelect + "\n" + """
            WHERE m.portal_id = @portalId
              AND p.facility_id = @facilityId
            """ + "\n" + patientFilter + "\nORDER BY m.created_on DESC, m.medication_id DESC;";
        AddScopeParameters(command, portalId, facilityId);
        if (patientId.HasValue)
        {
            command.Parameters.AddWithValue("@patientId", patientId.Value);
        }
        var medications = new List<MedicationDTO>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var medication = ReadMedication(reader);
            medication.FacilityName = facilityName;
            medications.Add(medication);
        }

        return medications;
    }

    public async Task<ApiResponse<MedicationListResponseDTO>> GetMedicationListAsync(
        MedicationListRequestDTO request,
        CancellationToken cancellationToken)
    {
        var facilityName = await GetFacilityNameAsync(
            request.PortalId, request.FacilityId, cancellationToken);
        if (facilityName is null)
        {
            return ApiResponse<MedicationListResponseDTO>.Fail(
                "The selected facility could not be found.");
        }

        var pageNumber = Math.Max(1, request.PageNumber);
        var pageSize = Math.Clamp(request.PageSize, 1, 100);
        var searchTerm = string.IsNullOrWhiteSpace(request.SearchTerm)
            ? null
            : request.SearchTerm.Trim();
        using var connection = await _database.OpenPortalConnectionAsync(
            request.PortalId, cancellationToken);
        var filter = BuildFilter(request.PatientId.HasValue, searchTerm is not null);
        using var countCommand = connection.CreateCommand();
        countCommand.CommandText = BuildCountQuery(filter);
        AddListParameters(countCommand, request, searchTerm);
        var totalCount = Convert.ToInt32(
            await countCommand.ExecuteScalarAsync(cancellationToken));

        using var command = connection.CreateCommand();
        command.CommandText = MedicationSelect + "\n" + filter
            + "\nORDER BY m.created_on DESC, m.medication_id DESC"
            + "\nLIMIT @pageSize OFFSET @offset;";
        AddListParameters(command, request, searchTerm);
        command.Parameters.AddWithValue("@pageSize", pageSize);
        command.Parameters.AddWithValue("@offset", (pageNumber - 1) * pageSize);

        var result = new MedicationListResponseDTO
        {
            TotalCount = totalCount,
            PageNumber = pageNumber,
            PageSize = pageSize
        };
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var medication = ReadMedication(reader);
            medication.FacilityName = facilityName;
            result.Items.Add(medication);
        }

        return ApiResponse<MedicationListResponseDTO>.Ok(result);
    }

    public async Task<ApiResponse<MedicationDTO>> GetMedicationByIdAsync(
        long medicationId,
        long portalId,
        long facilityId,
        CancellationToken cancellationToken)
    {
        var facilityName = await GetFacilityNameAsync(portalId, facilityId, cancellationToken);
        if (facilityName is null)
        {
            return ApiResponse<MedicationDTO>.Fail("The selected facility could not be found.");
        }

        using var connection = await _database.OpenPortalConnectionAsync(portalId, cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText = MedicationSelect + "\n" + """
            WHERE m.medication_id = @medicationId
              AND m.portal_id = @portalId
              AND p.facility_id = @facilityId
            LIMIT 1;
            """;
        command.Parameters.AddWithValue("@medicationId", medicationId);
        AddScopeParameters(command, portalId, facilityId);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return ApiResponse<MedicationDTO>.Fail("Medication not found.");
        }

        var medication = ReadMedication(reader);
        medication.FacilityName = facilityName;
        return ApiResponse<MedicationDTO>.Ok(medication);
    }

    public async Task<ApiResponse<MedicationDTO>> CreateMedicationAsync(
        MedicationWriteRequestDTO request,
        CancellationToken cancellationToken)
    {
        var dateError = ValidateDateRange(request);
        if (dateError is not null)
        {
            return ApiResponse<MedicationDTO>.Fail(dateError);
        }

        if (await GetFacilityNameAsync(
            request.PortalId, request.FacilityId, cancellationToken) is null)
        {
            return ApiResponse<MedicationDTO>.Fail("The selected facility could not be found.");
        }

        using var connection = await _database.OpenPortalConnectionAsync(
            request.PortalId, cancellationToken);
        var referenceError = await ValidatePatientAndProviderAsync(
            connection, request, null, null, cancellationToken);
        if (referenceError is not null)
        {
            return ApiResponse<MedicationDTO>.Fail(referenceError);
        }

        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO medications
                (portal_id, patient_id, provider_id, medication_name, strength,
                 dosage_form, dose, route, frequency, start_date, end_date, status)
            VALUES
                (@portalId, @patientId, @providerId, @medicationName, @strength,
                 @dosageForm, @dose, @route, @frequency, @startDate, @endDate, @status);
            """;
        AddWriteParameters(command, request);
        await command.ExecuteNonQueryAsync(cancellationToken);

        var created = await GetMedicationByIdAsync(
            command.LastInsertedId, request.PortalId, request.FacilityId, cancellationToken);
        return created.Success && created.Data is not null
            ? ApiResponse<MedicationDTO>.Ok(created.Data, "Medication created successfully.")
            : ApiResponse<MedicationDTO>.Fail("The medication was created but could not be loaded.");
    }

    public async Task<ApiResponse<MedicationDTO>> UpdateMedicationAsync(
        long medicationId,
        MedicationWriteRequestDTO request,
        CancellationToken cancellationToken)
    {
        var dateError = ValidateDateRange(request);
        if (dateError is not null)
        {
            return ApiResponse<MedicationDTO>.Fail(dateError);
        }

        var existing = await GetMedicationByIdAsync(
            medicationId, request.PortalId, request.FacilityId, cancellationToken);
        if (!existing.Success || existing.Data is null)
        {
            return existing;
        }

        using var connection = await _database.OpenPortalConnectionAsync(
            request.PortalId, cancellationToken);
        var referenceError = await ValidatePatientAndProviderAsync(
            connection,
            request,
            existing.Data.PatientId,
            existing.Data.ProviderId,
            cancellationToken);
        if (referenceError is not null)
        {
            return ApiResponse<MedicationDTO>.Fail(referenceError);
        }

        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE medications AS m
            SET patient_id = @patientId,
                provider_id = @providerId,
                medication_name = @medicationName,
                strength = @strength,
                dosage_form = @dosageForm,
                dose = @dose,
                route = @route,
                frequency = @frequency,
                start_date = @startDate,
                end_date = @endDate,
                status = @status
            WHERE m.medication_id = @medicationId
              AND m.portal_id = @portalId
              AND EXISTS (
                  SELECT 1 FROM patients p
                  WHERE p.patient_id = m.patient_id
                    AND p.portal_id = m.portal_id
                    AND p.facility_id = @facilityId
              );
            """;
        AddWriteParameters(command, request);
        command.Parameters.AddWithValue("@facilityId", request.FacilityId);
        command.Parameters.AddWithValue("@medicationId", medicationId);
        await command.ExecuteNonQueryAsync(cancellationToken);

        var updated = await GetMedicationByIdAsync(
            medicationId, request.PortalId, request.FacilityId, cancellationToken);
        return updated.Success && updated.Data is not null
            ? ApiResponse<MedicationDTO>.Ok(updated.Data, "Medication updated successfully.")
            : ApiResponse<MedicationDTO>.Fail("The medication was updated but could not be loaded.");
    }

    public async Task<ApiResponse<MedicationDTO>> DiscontinueMedicationAsync(
        long medicationId,
        long portalId,
        long facilityId,
        CancellationToken cancellationToken)
    {
        var existing = await GetMedicationByIdAsync(
            medicationId, portalId, facilityId, cancellationToken);
        if (!existing.Success || existing.Data is null)
        {
            return existing;
        }
        if (string.Equals(existing.Data.Status, "Discontinued", StringComparison.OrdinalIgnoreCase))
        {
            return ApiResponse<MedicationDTO>.Ok(
                existing.Data, "Medication is already discontinued.");
        }

        using var connection = await _database.OpenPortalConnectionAsync(portalId, cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE medications AS m
            SET status = 'Discontinued'
            WHERE m.medication_id = @medicationId
              AND m.portal_id = @portalId
              AND EXISTS (
                  SELECT 1 FROM patients p
                  WHERE p.patient_id = m.patient_id
                    AND p.portal_id = m.portal_id
                    AND p.facility_id = @facilityId
              )
              AND m.status <> 'Discontinued';
            """;
        command.Parameters.AddWithValue("@medicationId", medicationId);
        AddScopeParameters(command, portalId, facilityId);
        await command.ExecuteNonQueryAsync(cancellationToken);

        var discontinued = await GetMedicationByIdAsync(
            medicationId, portalId, facilityId, cancellationToken);
        return discontinued.Success && discontinued.Data is not null
            ? ApiResponse<MedicationDTO>.Ok(
                discontinued.Data, "Medication discontinued successfully.")
            : ApiResponse<MedicationDTO>.Fail("The medication could not be discontinued.");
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

    private static async Task<string?> ValidatePatientAndProviderAsync(
        MySql.Data.MySqlClient.MySqlConnection connection,
        MedicationWriteRequestDTO request,
        long? existingPatientId,
        long? existingProviderId,
        CancellationToken cancellationToken)
    {
        var patientActiveCondition = existingPatientId.HasValue
            ? "(is_active = 1 OR patient_id = @existingPatientId)"
            : "is_active = 1";
        var providerActiveCondition = existingProviderId.HasValue
            ? "(is_active = 1 OR provider_id = @existingProviderId)"
            : "is_active = 1";
        var providerValidation = request.ProviderId.HasValue
            ? $"""
                EXISTS(
                    SELECT 1 FROM providers
                    WHERE provider_id = @providerId
                      AND portal_id = @portalId
                      AND facility_id = @facilityId
                      AND {providerActiveCondition}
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
                {providerValidation} AS valid_provider;
            """;
        command.Parameters.AddWithValue("@patientId", request.PatientId);
        command.Parameters.AddWithValue("@portalId", request.PortalId);
        command.Parameters.AddWithValue("@facilityId", request.FacilityId);
        if (request.ProviderId.HasValue)
        {
            command.Parameters.AddWithValue("@providerId", request.ProviderId.Value);
        }
        if (existingPatientId.HasValue)
        {
            command.Parameters.AddWithValue("@existingPatientId", existingPatientId.Value);
        }
        if (request.ProviderId.HasValue && existingProviderId.HasValue)
        {
            command.Parameters.AddWithValue("@existingProviderId", existingProviderId.Value);
        }
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            throw new InvalidOperationException("Medication references could not be validated.");
        }
        if (!reader.GetBoolean(reader.GetOrdinal("valid_patient")))
        {
            return "Select an active patient from the selected facility.";
        }
        if (!reader.GetBoolean(reader.GetOrdinal("valid_provider")))
        {
            return "Select an active provider from the selected facility.";
        }

        return null;
    }

    private static string? ValidateDateRange(MedicationWriteRequestDTO request)
        => request.StartDate.HasValue
            && request.EndDate.HasValue
            && request.EndDate.Value.Date < request.StartDate.Value.Date
                ? "The medication end date cannot be before its start date."
                : null;

    private static string BuildCountQuery(string filter)
        => """
            SELECT COUNT(*)
            FROM medications m
            INNER JOIN patients p
                ON p.patient_id = m.patient_id
                AND p.portal_id = m.portal_id
            LEFT JOIN providers pr
                ON pr.provider_id = m.provider_id
                AND pr.portal_id = m.portal_id
                AND pr.facility_id = p.facility_id
            """ + "\n" + filter;

    private static string BuildFilter(bool hasPatientId, bool hasSearchTerm)
    {
        var filter = """
            WHERE m.portal_id = @portalId
              AND p.facility_id = @facilityId
            """;
        if (hasPatientId)
        {
            filter += "\n  AND m.patient_id = @patientId";
        }
        if (hasSearchTerm)
        {
            filter += "\n" + """
                AND (CAST(m.medication_id AS CHAR) LIKE CONCAT('%', @searchTerm, '%')
                   OR p.medical_record_number LIKE CONCAT('%', @searchTerm, '%')
                   OR p.first_name LIKE CONCAT('%', @searchTerm, '%')
                   OR p.last_name LIKE CONCAT('%', @searchTerm, '%')
                   OR pr.first_name LIKE CONCAT('%', @searchTerm, '%')
                   OR pr.last_name LIKE CONCAT('%', @searchTerm, '%')
                   OR m.medication_name LIKE CONCAT('%', @searchTerm, '%')
                   OR m.strength LIKE CONCAT('%', @searchTerm, '%')
                   OR m.dosage_form LIKE CONCAT('%', @searchTerm, '%')
                   OR m.dose LIKE CONCAT('%', @searchTerm, '%')
                   OR m.route LIKE CONCAT('%', @searchTerm, '%')
                   OR m.frequency LIKE CONCAT('%', @searchTerm, '%')
                   OR m.status LIKE CONCAT('%', @searchTerm, '%'))
                """;
        }
        return filter;
    }

    private static void AddListParameters(
        MySql.Data.MySqlClient.MySqlCommand command,
        MedicationListRequestDTO request,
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

    private static void AddScopeParameters(
        MySql.Data.MySqlClient.MySqlCommand command,
        long portalId,
        long facilityId)
    {
        command.Parameters.AddWithValue("@portalId", portalId);
        command.Parameters.AddWithValue("@facilityId", facilityId);
    }

    private static void AddWriteParameters(
        MySql.Data.MySqlClient.MySqlCommand command,
        MedicationWriteRequestDTO request)
    {
        command.Parameters.AddWithValue("@portalId", request.PortalId);
        command.Parameters.AddWithValue("@patientId", request.PatientId);
        command.Parameters.AddWithValue("@providerId", request.ProviderId.HasValue
            ? request.ProviderId.Value
            : DBNull.Value);
        command.Parameters.AddWithValue("@medicationName", request.MedicationName.Trim());
        command.Parameters.AddWithValue("@strength", OptionalValue(request.Strength));
        command.Parameters.AddWithValue("@dosageForm", OptionalValue(request.DosageForm));
        command.Parameters.AddWithValue("@dose", OptionalValue(request.Dose));
        command.Parameters.AddWithValue("@route", OptionalValue(request.Route));
        command.Parameters.AddWithValue("@frequency", OptionalValue(request.Frequency));
        command.Parameters.AddWithValue("@startDate", request.StartDate.HasValue
            ? request.StartDate.Value.Date
            : DBNull.Value);
        command.Parameters.AddWithValue("@endDate", request.EndDate.HasValue
            ? request.EndDate.Value.Date
            : DBNull.Value);
        command.Parameters.AddWithValue("@status", request.Status.Trim());
    }

    private static object OptionalValue(string? value)
        => string.IsNullOrWhiteSpace(value) ? DBNull.Value : value.Trim();

    private static MedicationDTO ReadMedication(DbDataReader reader)
        => new()
        {
            MedicationId = reader.GetInt64(reader.GetOrdinal("medication_id")),
            PortalId = reader.GetInt64(reader.GetOrdinal("portal_id")),
            FacilityId = reader.GetInt64(reader.GetOrdinal("facility_id")),
            PatientId = reader.GetInt64(reader.GetOrdinal("patient_id")),
            PatientName = reader.GetString(reader.GetOrdinal("patient_name")),
            ProviderId = ReadNullableInt64(reader, "provider_id"),
            ProviderName = reader.GetString(reader.GetOrdinal("provider_name")),
            MedicationName = reader.GetString(reader.GetOrdinal("medication_name")),
            Strength = ReadNullableString(reader, "strength"),
            DosageForm = ReadNullableString(reader, "dosage_form"),
            Dose = ReadNullableString(reader, "dose"),
            Route = ReadNullableString(reader, "route"),
            Frequency = ReadNullableString(reader, "frequency"),
            StartDate = ReadNullableDate(reader, "start_date"),
            EndDate = ReadNullableDate(reader, "end_date"),
            Status = reader.GetString(reader.GetOrdinal("status")),
            CreatedOn = reader.GetDateTime(reader.GetOrdinal("created_on"))
        };

    private static long? ReadNullableInt64(DbDataReader reader, string columnName)
    {
        var ordinal = reader.GetOrdinal(columnName);
        return reader.IsDBNull(ordinal) ? null : reader.GetInt64(ordinal);
    }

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
