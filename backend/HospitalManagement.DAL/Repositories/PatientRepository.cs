using System.Data.Common;
using HospitalManagement.DAL.Database;
using HospitalManagement.DAL.Interfaces;
using HospitalManagement.DTO.Common;
using HospitalManagement.DTO.Patient;

namespace HospitalManagement.DAL.Repositories;

public sealed class PatientRepository : IPatientRepository
{
    private readonly AdminDbContext _database;

    public PatientRepository(AdminDbContext database)
    {
        _database = database;
    }

    public async Task<IReadOnlyList<PatientAccountOptionDTO>> GetPatientAccountOptionsAsync(
        long portalId,
        CancellationToken cancellationToken)
    {
        using var connection = await _database.OpenPortalConnectionAsync(portalId, cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT patient_id, facility_id, medical_record_number,
                   CONCAT_WS(' ', first_name, last_name) AS patient_name
            FROM patients
            WHERE portal_id = @portalId
              AND is_active = 1
            ORDER BY last_name, first_name, patient_id;
            """;
        command.Parameters.AddWithValue("@portalId", portalId);

        var options = new List<PatientAccountOptionDTO>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            options.Add(new PatientAccountOptionDTO
            {
                PatientId = reader.GetInt64(reader.GetOrdinal("patient_id")),
                FacilityId = reader.GetInt64(reader.GetOrdinal("facility_id")),
                MedicalRecordNumber = reader.GetString(reader.GetOrdinal("medical_record_number")),
                PatientName = reader.GetString(reader.GetOrdinal("patient_name"))
            });
        }

        return options;
    }

    public async Task<ApiResponse<PatientDTO>> CreatePatientAsync(
        PatientDTO patient,
        CancellationToken cancellationToken)
    {
        using var connection = await _database.OpenPortalConnectionAsync(patient.PortalId, cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO patients
                (portal_id, facility_id, medical_record_number, first_name, last_name,
                 middle_name, ssn_last4, dob, gender, race, marital_status,
                 address_line1, address_line2, city, state, postal_code, phone, email,
                 emergency_contact_name, emergency_contact_phone, is_active)
            VALUES
                (@portalId, @facilityId, @mrn, @firstName, @lastName, @middleName,
                 @ssnLast4, @dob, @gender, @race, @maritalStatus,
                 @addressLine1, @addressLine2, @city, @state, @postalCode, @phone, @email,
                 @emergencyName, @emergencyPhone, @isActive);
            """;
        AddPatientParameters(command, patient);
        await command.ExecuteNonQueryAsync(cancellationToken);
        var created = await GetPatientByIdAsync(
            command.LastInsertedId, patient.PortalId, patient.FacilityId, cancellationToken);
        return created.Success && created.Data is not null
            ? ApiResponse<PatientDTO>.Ok(created.Data, "Patient created successfully.")
            : ApiResponse<PatientDTO>.Fail("The patient was created but could not be loaded.");
    }

    public async Task<ApiResponse<PatientDTO>> GetPatientByIdAsync(
        long patientId,
        long portalId,
        long facilityId,
        CancellationToken cancellationToken)
    {
        using var connection = await _database.OpenPortalConnectionAsync(portalId, cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT patient_id, portal_id, facility_id, medical_record_number, first_name,
                   last_name, middle_name, ssn_last4, dob, gender, race, marital_status,
                   address_line1, address_line2, city, state, postal_code, phone, email,
                   emergency_contact_name, emergency_contact_phone, is_active, created_on, updated_on
            FROM patients
            WHERE patient_id = @patientId AND portal_id = @portalId AND facility_id = @facilityId
            LIMIT 1;
            """;
        command.Parameters.AddWithValue("@patientId", patientId);
        command.Parameters.AddWithValue("@portalId", portalId);
        command.Parameters.AddWithValue("@facilityId", facilityId);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken)
            ? ApiResponse<PatientDTO>.Ok(ReadPatient(reader))
            : ApiResponse<PatientDTO>.Fail("Patient not found.");
    }

    public async Task<ApiResponse<PatientDTO>> UpdatePatientAsync(
        PatientDTO patient,
        CancellationToken cancellationToken)
    {
        using var connection = await _database.OpenPortalConnectionAsync(patient.PortalId, cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE patients
            SET facility_id = @facilityId,
                medical_record_number = @mrn,
                first_name = @firstName,
                last_name = @lastName,
                middle_name = @middleName,
                ssn_last4 = @ssnLast4,
                dob = @dob,
                gender = @gender,
                race = @race,
                marital_status = @maritalStatus,
                address_line1 = @addressLine1,
                address_line2 = @addressLine2,
                city = @city,
                state = @state,
                postal_code = @postalCode,
                phone = @phone,
                email = @email,
                emergency_contact_name = @emergencyName,
                emergency_contact_phone = @emergencyPhone,
                is_active = @isActive
            WHERE patient_id = @patientId AND portal_id = @portalId AND facility_id = @facilityId;
            """;
        AddPatientParameters(command, patient);
        command.Parameters.AddWithValue("@patientId", patient.PatientId);
        var updated = await command.ExecuteNonQueryAsync(cancellationToken);
        if (updated == 0)
        {
            var exists = await GetPatientByIdAsync(
                patient.PatientId, patient.PortalId, patient.FacilityId, cancellationToken);
            if (!exists.Success)
            {
                return exists;
            }
        }

        var updatedPatient = await GetPatientByIdAsync(
            patient.PatientId, patient.PortalId, patient.FacilityId, cancellationToken);
        return updatedPatient.Success && updatedPatient.Data is not null
            ? ApiResponse<PatientDTO>.Ok(updatedPatient.Data, "Patient updated successfully.")
            : ApiResponse<PatientDTO>.Fail("The patient was updated but could not be loaded.");
    }

    public async Task<ApiResponse<PatientDTO>> DeletePatientAsync(
        long patientId,
        long portalId,
        long facilityId,
        CancellationToken cancellationToken)
    {
        using var connection = await _database.OpenPortalConnectionAsync(portalId, cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText = """
            UPDATE patients SET is_active = 0
            WHERE patient_id = @patientId AND portal_id = @portalId AND facility_id = @facilityId;
            """;
        command.Parameters.AddWithValue("@patientId", patientId);
        command.Parameters.AddWithValue("@portalId", portalId);
        command.Parameters.AddWithValue("@facilityId", facilityId);
        if (await command.ExecuteNonQueryAsync(cancellationToken) == 0)
        {
            return ApiResponse<PatientDTO>.Fail("Patient not found.");
        }

        var deactivatedPatient = await GetPatientByIdAsync(patientId, portalId, facilityId, cancellationToken);
        return deactivatedPatient.Success && deactivatedPatient.Data is not null
            ? ApiResponse<PatientDTO>.Ok(deactivatedPatient.Data, "Patient deactivated successfully.")
            : ApiResponse<PatientDTO>.Fail("The patient was deactivated but could not be loaded.");
    }

    public async Task<ApiResponse<PatientListResponseDTO>> GetPatientsAsync(
        PatientListRequestDTO request,
        CancellationToken cancellationToken)
    {
        var pageNumber = Math.Max(1, request.PageNumber);
        var pageSize = Math.Clamp(request.PageSize, 1, 100);
        var searchTerm = string.IsNullOrWhiteSpace(request.SearchTerm) ? null : request.SearchTerm.Trim();
        using var connection = await _database.OpenPortalConnectionAsync(request.PortalId, cancellationToken);
        using var countCommand = connection.CreateCommand();
        countCommand.CommandText = """
            SELECT COUNT(*)
            FROM patients
            WHERE portal_id = @portalId
              AND facility_id = @facilityId
              AND (@patientId IS NULL OR patient_id = @patientId)
              AND (@searchTerm IS NULL OR medical_record_number LIKE CONCAT('%', @searchTerm, '%')
                   OR first_name LIKE CONCAT('%', @searchTerm, '%')
                   OR last_name LIKE CONCAT('%', @searchTerm, '%')
                   OR phone LIKE CONCAT('%', @searchTerm, '%'));
            """;
        AddListParameters(countCommand, request, searchTerm);
        var totalCount = Convert.ToInt32(await countCommand.ExecuteScalarAsync(cancellationToken));

        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT patient_id, portal_id, facility_id, medical_record_number, first_name,
                   last_name, middle_name, ssn_last4, dob, gender, race, marital_status,
                   address_line1, address_line2, city, state, postal_code, phone, email,
                   emergency_contact_name, emergency_contact_phone, is_active, created_on, updated_on
            FROM patients
            WHERE portal_id = @portalId
              AND facility_id = @facilityId
              AND (@patientId IS NULL OR patient_id = @patientId)
              AND (@searchTerm IS NULL OR medical_record_number LIKE CONCAT('%', @searchTerm, '%')
                   OR first_name LIKE CONCAT('%', @searchTerm, '%')
                   OR last_name LIKE CONCAT('%', @searchTerm, '%')
                   OR phone LIKE CONCAT('%', @searchTerm, '%'))
            ORDER BY last_name, first_name, patient_id
            LIMIT @pageSize OFFSET @offset;
            """;
        AddListParameters(command, request, searchTerm);
        command.Parameters.AddWithValue("@pageSize", pageSize);
        command.Parameters.AddWithValue("@offset", (pageNumber - 1) * pageSize);
        var patients = new List<PatientDTO>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            patients.Add(ReadPatient(reader));
        }

        return ApiResponse<PatientListResponseDTO>.Ok(new PatientListResponseDTO
        {
            Patients = patients,
            Items = patients,
            TotalCount = totalCount,
            PageNumber = pageNumber,
            PageSize = pageSize,
            TotalPages = (int)Math.Ceiling((double)totalCount / pageSize)
        });
    }

    private static void AddPatientParameters(
        MySql.Data.MySqlClient.MySqlCommand command,
        PatientDTO patient)
    {
        command.Parameters.AddWithValue("@portalId", patient.PortalId);
        command.Parameters.AddWithValue("@facilityId", patient.FacilityId);
        command.Parameters.AddWithValue("@mrn", patient.MedicalRecordNumber.Trim());
        command.Parameters.AddWithValue("@firstName", patient.FirstName.Trim());
        command.Parameters.AddWithValue("@lastName", patient.LastName.Trim());
        command.Parameters.AddWithValue("@middleName", NullIfEmpty(patient.MiddleName));
        var digits = new string(patient.Ssn.Where(char.IsDigit).ToArray());
        command.Parameters.AddWithValue("@ssnLast4", digits.Length < 4 ? DBNull.Value : digits[^4..]);
        command.Parameters.AddWithValue("@dob", patient.Dob.HasValue ? patient.Dob.Value.Date : DBNull.Value);
        command.Parameters.AddWithValue("@gender", NullIfEmpty(patient.Gender));
        command.Parameters.AddWithValue("@race", NullIfEmpty(patient.Race));
        command.Parameters.AddWithValue("@maritalStatus", NullIfEmpty(patient.MaritalStatus));
        command.Parameters.AddWithValue("@addressLine1", NullIfEmpty(
            string.IsNullOrWhiteSpace(patient.AddressLine1) ? patient.Address : patient.AddressLine1));
        command.Parameters.AddWithValue("@addressLine2", NullIfEmpty(patient.AddressLine2));
        command.Parameters.AddWithValue("@city", NullIfEmpty(patient.City));
        command.Parameters.AddWithValue("@state", NullIfEmpty(patient.State));
        command.Parameters.AddWithValue("@postalCode", NullIfEmpty(
            string.IsNullOrWhiteSpace(patient.PostalCode) ? patient.ZipCode : patient.PostalCode));
        command.Parameters.AddWithValue("@phone", NullIfEmpty(patient.Phone));
        command.Parameters.AddWithValue("@email", NullIfEmpty(patient.Email));
        command.Parameters.AddWithValue("@emergencyName", NullIfEmpty(patient.EmergencyContactName));
        command.Parameters.AddWithValue("@emergencyPhone", NullIfEmpty(patient.EmergencyContactPhone));
        command.Parameters.AddWithValue("@isActive", patient.IsActive);
    }

    private static void AddListParameters(
        MySql.Data.MySqlClient.MySqlCommand command,
        PatientListRequestDTO request,
        string? searchTerm)
    {
        command.Parameters.AddWithValue("@portalId", request.PortalId);
        command.Parameters.AddWithValue("@facilityId", request.FacilityId);
        command.Parameters.AddWithValue("@patientId", request.PatientId.HasValue
            ? request.PatientId.Value
            : DBNull.Value);
        command.Parameters.AddWithValue("@searchTerm", searchTerm is null ? DBNull.Value : searchTerm);
    }

    private static object NullIfEmpty(string? value)
        => string.IsNullOrWhiteSpace(value) ? DBNull.Value : value.Trim();

    private static PatientDTO ReadPatient(DbDataReader reader)
    {
        var addressLine1 = ReadNullableString(reader, "address_line1") ?? string.Empty;
        var postalCode = ReadNullableString(reader, "postal_code") ?? string.Empty;
        return new PatientDTO
        {
            PatientId = reader.GetInt64(reader.GetOrdinal("patient_id")),
            PortalId = reader.GetInt64(reader.GetOrdinal("portal_id")),
            FacilityId = reader.GetInt64(reader.GetOrdinal("facility_id")),
            MedicalRecordNumber = reader.GetString(reader.GetOrdinal("medical_record_number")),
            FirstName = reader.GetString(reader.GetOrdinal("first_name")),
            LastName = reader.GetString(reader.GetOrdinal("last_name")),
            MiddleName = ReadNullableString(reader, "middle_name") ?? string.Empty,
            Ssn = ReadNullableString(reader, "ssn_last4") is { } last4 ? $"***-**-{last4}" : string.Empty,
            Dob = ReadNullableDate(reader, "dob"),
            Gender = ReadNullableString(reader, "gender") ?? string.Empty,
            Race = ReadNullableString(reader, "race") ?? string.Empty,
            MaritalStatus = ReadNullableString(reader, "marital_status") ?? string.Empty,
            Address = addressLine1,
            AddressLine1 = addressLine1,
            AddressLine2 = ReadNullableString(reader, "address_line2") ?? string.Empty,
            City = ReadNullableString(reader, "city") ?? string.Empty,
            State = ReadNullableString(reader, "state") ?? string.Empty,
            ZipCode = postalCode,
            PostalCode = postalCode,
            Phone = ReadNullableString(reader, "phone") ?? string.Empty,
            Email = ReadNullableString(reader, "email") ?? string.Empty,
            EmergencyContactName = ReadNullableString(reader, "emergency_contact_name") ?? string.Empty,
            EmergencyContactPhone = ReadNullableString(reader, "emergency_contact_phone") ?? string.Empty,
            IsActive = reader.GetBoolean(reader.GetOrdinal("is_active")),
            CreatedOn = ReadNullableDate(reader, "created_on"),
            UpdatedOn = ReadNullableDate(reader, "updated_on")
        };
    }

    private static string? ReadNullableString(DbDataReader reader, string columnName)
    {
        var ordinal = reader.GetOrdinal(columnName);
        return reader.IsDBNull(ordinal) ? null : reader.GetString(ordinal);
    }

    private static DateTime? ReadNullableDate(DbDataReader reader, string columnName)
    {
        var ordinal = reader.GetOrdinal(columnName);
        return reader.IsDBNull(ordinal) ? null : reader.GetDateTime(ordinal);
    }
}
