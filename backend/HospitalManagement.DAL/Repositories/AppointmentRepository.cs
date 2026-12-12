using System.Data.Common;
using HospitalManagement.DAL.Database;
using HospitalManagement.DAL.Interfaces;
using HospitalManagement.DTO.Appointment;
using HospitalManagement.DTO.Common;
using MySql.Data.MySqlClient;

namespace HospitalManagement.DAL.Repositories;

public sealed class AppointmentRepository : IAppointmentRepository
{
    private readonly AdminDbContext _database;

    public AppointmentRepository(AdminDbContext database)
    {
        _database = database;
    }

    public async Task<ApiResponse<AppointmentListResponseDTO>> GetAppointmentsAsync(
        AppointmentListRequestDTO request,
        CancellationToken cancellationToken)
    {
        var facilityName = await GetFacilityNameAsync(
            request.PortalId, request.FacilityId, cancellationToken);
        if (facilityName is null)
        {
            return ApiResponse<AppointmentListResponseDTO>.Fail("The selected facility could not be found.");
        }

        var pageNumber = Math.Max(1, request.PageNumber);
        var pageSize = Math.Clamp(request.PageSize, 1, 100);
        var searchTerm = string.IsNullOrWhiteSpace(request.SearchTerm)
            ? null
            : request.SearchTerm.Trim();
        using var connection = await _database.OpenPortalConnectionAsync(
            request.PortalId, cancellationToken);
        var filter = BuildFilter(searchTerm is not null, request.AppointmentDate.HasValue);
        using var countCommand = connection.CreateCommand();
        countCommand.CommandText = """
            SELECT COUNT(*)
            FROM appointments a
            INNER JOIN patients p
                ON p.patient_id = a.patient_id
                AND p.portal_id = a.portal_id
                AND p.facility_id = a.facility_id
            INNER JOIN providers pr
                ON pr.provider_id = a.provider_id
                AND pr.portal_id = a.portal_id
                AND pr.facility_id = a.facility_id
            """ + "\n" + filter + ";";
        AddListParameters(countCommand, request, searchTerm);
        var totalCount = Convert.ToInt32(await countCommand.ExecuteScalarAsync(cancellationToken));

        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT a.appointment_id, a.portal_id, a.facility_id, a.patient_id,
                   CONCAT_WS(' ', p.first_name, p.last_name) AS patient_name,
                   a.provider_id,
                   CONCAT_WS(' ', pr.first_name, pr.last_name) AS provider_name,
                   a.appointment_date, a.appointment_type, a.reason, a.status, a.notes,
                   a.created_on, a.updated_on
            FROM appointments a
            INNER JOIN patients p
                ON p.patient_id = a.patient_id
                AND p.portal_id = a.portal_id
                AND p.facility_id = a.facility_id
            INNER JOIN providers pr
                ON pr.provider_id = a.provider_id
                AND pr.portal_id = a.portal_id
                AND pr.facility_id = a.facility_id
            """ + "\n" + filter
            + "\nORDER BY a.appointment_date DESC, a.appointment_id DESC"
            + "\nLIMIT @pageSize OFFSET @offset;";
        AddListParameters(command, request, searchTerm);
        command.Parameters.AddWithValue("@pageSize", pageSize);
        command.Parameters.AddWithValue("@offset", (pageNumber - 1) * pageSize);

        var appointments = new List<AppointmentDTO>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var appointment = ReadAppointment(reader);
            appointment.FacilityName = facilityName;
            appointments.Add(appointment);
        }

        return ApiResponse<AppointmentListResponseDTO>.Ok(new AppointmentListResponseDTO
        {
            Items = appointments,
            TotalCount = totalCount,
            PageNumber = pageNumber,
            PageSize = pageSize
        });
    }

    public async Task<ApiResponse<AppointmentDTO>> CreateAppointmentAsync(
        AppointmentWriteRequestDTO request,
        CancellationToken cancellationToken)
    {
        if (request.AppointmentDate == default)
        {
            return ApiResponse<AppointmentDTO>.Fail("An appointment date and time is required.");
        }

        using var connection = await _database.OpenPortalConnectionAsync(
            request.PortalId, cancellationToken);
        var referenceError = await ValidatePatientAndProviderAsync(connection, request, cancellationToken);
        if (referenceError is not null)
        {
            return ApiResponse<AppointmentDTO>.Fail(referenceError);
        }

        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO appointments
                (portal_id, facility_id, patient_id, provider_id, appointment_date,
                 appointment_type, reason, status, notes)
            VALUES
                (@portalId, @facilityId, @patientId, @providerId, @appointmentDate,
                 @appointmentType, @reason, @status, @notes);
            """;
        AddWriteParameters(command, request);
        await command.ExecuteNonQueryAsync(cancellationToken);

        var created = await GetAppointmentByIdAsync(
            command.LastInsertedId, request.PortalId, request.FacilityId, cancellationToken);
        return created.Success && created.Data is not null
            ? ApiResponse<AppointmentDTO>.Ok(created.Data, "Appointment created successfully.")
            : ApiResponse<AppointmentDTO>.Fail("The appointment was created but could not be loaded.");
    }

    public async Task<ApiResponse<AppointmentDTO>> GetAppointmentByIdAsync(
        long appointmentId,
        long portalId,
        long facilityId,
        CancellationToken cancellationToken)
    {
        var facilityName = await GetFacilityNameAsync(portalId, facilityId, cancellationToken);
        if (facilityName is null)
        {
            return ApiResponse<AppointmentDTO>.Fail("The selected facility could not be found.");
        }

        using var connection = await _database.OpenPortalConnectionAsync(portalId, cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT a.appointment_id, a.portal_id, a.facility_id, a.patient_id,
                   CONCAT_WS(' ', p.first_name, p.last_name) AS patient_name,
                   a.provider_id,
                   CONCAT_WS(' ', pr.first_name, pr.last_name) AS provider_name,
                   a.appointment_date, a.appointment_type, a.reason, a.status, a.notes,
                   a.created_on, a.updated_on
            FROM appointments a
            INNER JOIN patients p
                ON p.patient_id = a.patient_id
                AND p.portal_id = a.portal_id
                AND p.facility_id = a.facility_id
            INNER JOIN providers pr
                ON pr.provider_id = a.provider_id
                AND pr.portal_id = a.portal_id
                AND pr.facility_id = a.facility_id
            WHERE a.appointment_id = @appointmentId
              AND a.portal_id = @portalId
              AND a.facility_id = @facilityId
            LIMIT 1;
            """;
        command.Parameters.AddWithValue("@appointmentId", appointmentId);
        command.Parameters.AddWithValue("@portalId", portalId);
        command.Parameters.AddWithValue("@facilityId", facilityId);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return ApiResponse<AppointmentDTO>.Fail("Appointment not found.");
        }

        var appointment = ReadAppointment(reader);
        appointment.FacilityName = facilityName;
        return ApiResponse<AppointmentDTO>.Ok(appointment);
    }

    public async Task<ApiResponse<AppointmentDTO>> UpdateAppointmentAsync(
        long appointmentId,
        AppointmentWriteRequestDTO request,
        CancellationToken cancellationToken)
    {
        if (request.AppointmentDate == default)
        {
            return ApiResponse<AppointmentDTO>.Fail("An appointment date and time is required.");
        }

        using var connection = await _database.OpenPortalConnectionAsync(
            request.PortalId, cancellationToken);
        var referenceError = await ValidatePatientAndProviderAsync(connection, request, cancellationToken);
        if (referenceError is not null)
        {
            return ApiResponse<AppointmentDTO>.Fail(referenceError);
        }

        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE appointments
            SET patient_id = @patientId,
                provider_id = @providerId,
                appointment_date = @appointmentDate,
                appointment_type = @appointmentType,
                reason = @reason,
                status = @status,
                notes = @notes,
                updated_on = CURRENT_TIMESTAMP
            WHERE appointment_id = @appointmentId
              AND portal_id = @portalId
              AND facility_id = @facilityId;
            """;
        AddWriteParameters(command, request);
        command.Parameters.AddWithValue("@appointmentId", appointmentId);
        if (await command.ExecuteNonQueryAsync(cancellationToken) == 0)
        {
            var existing = await GetAppointmentByIdAsync(
                appointmentId, request.PortalId, request.FacilityId, cancellationToken);
            if (!existing.Success)
            {
                return existing;
            }
        }

        var updated = await GetAppointmentByIdAsync(
            appointmentId, request.PortalId, request.FacilityId, cancellationToken);
        return updated.Success && updated.Data is not null
            ? ApiResponse<AppointmentDTO>.Ok(updated.Data, "Appointment updated successfully.")
            : ApiResponse<AppointmentDTO>.Fail("The appointment was updated but could not be loaded.");
    }

    public async Task<ApiResponse<AppointmentDTO>> CancelAppointmentAsync(
        long appointmentId,
        long portalId,
        long facilityId,
        CancellationToken cancellationToken)
    {
        var existing = await GetAppointmentByIdAsync(
            appointmentId, portalId, facilityId, cancellationToken);
        if (!existing.Success || existing.Data is null)
        {
            return existing;
        }
        if (string.Equals(existing.Data.Status, "Cancelled", StringComparison.OrdinalIgnoreCase))
        {
            return ApiResponse<AppointmentDTO>.Ok(existing.Data, "Appointment is already cancelled.");
        }

        using var connection = await _database.OpenPortalConnectionAsync(portalId, cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE appointments
            SET status = 'Cancelled', updated_on = CURRENT_TIMESTAMP
            WHERE appointment_id = @appointmentId
              AND portal_id = @portalId
              AND facility_id = @facilityId
              AND status <> 'Cancelled';
            """;
        command.Parameters.AddWithValue("@appointmentId", appointmentId);
        command.Parameters.AddWithValue("@portalId", portalId);
        command.Parameters.AddWithValue("@facilityId", facilityId);
        await command.ExecuteNonQueryAsync(cancellationToken);

        var cancelled = await GetAppointmentByIdAsync(
            appointmentId, portalId, facilityId, cancellationToken);
        return cancelled.Success && cancelled.Data is not null
            ? ApiResponse<AppointmentDTO>.Ok(cancelled.Data, "Appointment cancelled successfully.")
            : ApiResponse<AppointmentDTO>.Fail("The appointment could not be cancelled.");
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
        MySqlConnection connection,
        AppointmentWriteRequestDTO request,
        CancellationToken cancellationToken)
    {
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT
                EXISTS(
                    SELECT 1 FROM patients
                    WHERE patient_id = @patientId
                      AND portal_id = @portalId
                      AND facility_id = @facilityId
                      AND is_active = 1
                ) AS valid_patient,
                EXISTS(
                    SELECT 1 FROM providers
                    WHERE provider_id = @providerId
                      AND portal_id = @portalId
                      AND facility_id = @facilityId
                      AND is_active = 1
                ) AS valid_provider;
            """;
        command.Parameters.AddWithValue("@patientId", request.PatientId);
        command.Parameters.AddWithValue("@providerId", request.ProviderId);
        command.Parameters.AddWithValue("@portalId", request.PortalId);
        command.Parameters.AddWithValue("@facilityId", request.FacilityId);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            throw new InvalidOperationException("Appointment references could not be validated.");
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

    private static string BuildFilter(bool hasSearchTerm, bool hasAppointmentDate)
    {
        var filter = """
            WHERE a.portal_id = @portalId
              AND a.facility_id = @facilityId
            """;
        if (hasSearchTerm)
        {
            filter += "\n" + """
                AND (CAST(a.appointment_id AS CHAR) LIKE CONCAT('%', @searchTerm, '%')
                     OR p.medical_record_number LIKE CONCAT('%', @searchTerm, '%')
                     OR p.first_name LIKE CONCAT('%', @searchTerm, '%')
                     OR p.last_name LIKE CONCAT('%', @searchTerm, '%')
                     OR pr.first_name LIKE CONCAT('%', @searchTerm, '%')
                     OR pr.last_name LIKE CONCAT('%', @searchTerm, '%')
                     OR a.appointment_type LIKE CONCAT('%', @searchTerm, '%')
                     OR a.reason LIKE CONCAT('%', @searchTerm, '%')
                     OR a.status LIKE CONCAT('%', @searchTerm, '%'))
                """;
        }
        if (hasAppointmentDate)
        {
            filter += "\nAND a.appointment_date >= @appointmentDate"
                + "\nAND a.appointment_date < DATE_ADD(@appointmentDate, INTERVAL 1 DAY)";
        }

        return filter;
    }

    private static void AddListParameters(
        MySqlCommand command,
        AppointmentListRequestDTO request,
        string? searchTerm)
    {
        command.Parameters.AddWithValue("@portalId", request.PortalId);
        command.Parameters.AddWithValue("@facilityId", request.FacilityId);
        if (request.AppointmentDate.HasValue)
        {
            command.Parameters.AddWithValue("@appointmentDate", request.AppointmentDate.Value.Date);
        }
        if (searchTerm is not null)
        {
            command.Parameters.AddWithValue("@searchTerm", searchTerm);
        }
    }

    private static void AddWriteParameters(
        MySqlCommand command,
        AppointmentWriteRequestDTO request)
    {
        command.Parameters.AddWithValue("@portalId", request.PortalId);
        command.Parameters.AddWithValue("@facilityId", request.FacilityId);
        command.Parameters.AddWithValue("@patientId", request.PatientId);
        command.Parameters.AddWithValue("@providerId", request.ProviderId);
        command.Parameters.AddWithValue("@appointmentDate", request.AppointmentDate);
        command.Parameters.AddWithValue("@appointmentType", request.AppointmentType.Trim());
        command.Parameters.AddWithValue("@reason", request.Reason.Trim());
        command.Parameters.AddWithValue("@status", request.Status.Trim());
        command.Parameters.AddWithValue(
            "@notes",
            string.IsNullOrWhiteSpace(request.Notes) ? DBNull.Value : request.Notes.Trim());
    }

    private static AppointmentDTO ReadAppointment(DbDataReader reader)
        => new()
        {
            AppointmentId = reader.GetInt64(reader.GetOrdinal("appointment_id")),
            PortalId = reader.GetInt64(reader.GetOrdinal("portal_id")),
            FacilityId = reader.GetInt64(reader.GetOrdinal("facility_id")),
            PatientId = reader.GetInt64(reader.GetOrdinal("patient_id")),
            PatientName = reader.GetString(reader.GetOrdinal("patient_name")),
            ProviderId = reader.GetInt64(reader.GetOrdinal("provider_id")),
            ProviderName = reader.GetString(reader.GetOrdinal("provider_name")),
            AppointmentDate = reader.GetDateTime(reader.GetOrdinal("appointment_date")),
            AppointmentType = reader.IsDBNull(reader.GetOrdinal("appointment_type"))
                ? string.Empty
                : reader.GetString(reader.GetOrdinal("appointment_type")),
            Reason = reader.IsDBNull(reader.GetOrdinal("reason"))
                ? string.Empty
                : reader.GetString(reader.GetOrdinal("reason")),
            Status = reader.GetString(reader.GetOrdinal("status")),
            Notes = reader.IsDBNull(reader.GetOrdinal("notes"))
                ? string.Empty
                : reader.GetString(reader.GetOrdinal("notes")),
            CreatedOn = reader.GetDateTime(reader.GetOrdinal("created_on")),
            UpdatedOn = reader.IsDBNull(reader.GetOrdinal("updated_on"))
                ? null
                : reader.GetDateTime(reader.GetOrdinal("updated_on"))
        };
}
