using Microsoft.Extensions.Logging;
using MySql.Data.MySqlClient;

namespace HospitalManagement.DAL.Database;

public sealed class DevelopmentPortalDemoSeeder
{
    private readonly AdminDbContext _database;
    private readonly ILogger<DevelopmentPortalDemoSeeder> _logger;

    public DevelopmentPortalDemoSeeder(
        AdminDbContext database,
        ILogger<DevelopmentPortalDemoSeeder> logger)
    {
        _database = database;
        _logger = logger;
    }

    public async Task SeedAsync(CancellationToken cancellationToken)
    {
        var portals = new List<(long PortalId, string DatabaseName)>();
        using (var connection = await _database.OpenConnectionAsync(cancellationToken))
        using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                SELECT portal_id, database_name
                FROM portals
                WHERE is_active = 1
                ORDER BY portal_id;
                """;
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                portals.Add((reader.GetInt64(0), reader.GetString(1)));
            }
        }

        var createdCount = 0;
        var facilityCount = 0;
        foreach (var portal in portals)
        {
            await _database.ProvisionPortalDatabaseAsync(portal.DatabaseName, cancellationToken);

            var facilityIds = new List<long>();
            using (var connection = await _database.OpenConnectionAsync(cancellationToken))
            using (var command = connection.CreateCommand())
            {
                command.CommandText = """
                    SELECT facility_id
                    FROM facilities
                    WHERE portal_id = @portalId AND is_active = 1
                    ORDER BY facility_id;
                    """;
                command.Parameters.AddWithValue("@portalId", portal.PortalId);
                await using var reader = await command.ExecuteReaderAsync(cancellationToken);
                while (await reader.ReadAsync(cancellationToken))
                {
                    facilityIds.Add(reader.GetInt64(0));
                }
            }

            using var portalConnection = await _database.OpenPortalConnectionAsync(
                portal.PortalId,
                cancellationToken);
            foreach (var facilityId in facilityIds)
            {
                facilityCount++;
                var identity = $"DEMO-HMS-{portal.PortalId}-{facilityId}";
                var patient = await EnsurePatientAsync(
                    portalConnection, portal.PortalId, facilityId, identity, cancellationToken);
                var provider = await EnsureProviderAsync(
                    portalConnection, portal.PortalId, facilityId, cancellationToken);
                var appointment = await EnsureAppointmentAsync(
                    portalConnection, portal.PortalId, facilityId, patient.Id, provider.Id, cancellationToken);
                var encounter = await EnsureEncounterAsync(
                    portalConnection, portal.PortalId, facilityId, patient.Id, provider.Id, appointment.Id, cancellationToken);

                createdCount += CountCreated(
                    patient, provider, appointment, encounter,
                    await EnsureMedicationAsync(portalConnection, portal.PortalId, patient.Id, provider.Id, cancellationToken),
                    await EnsureLabAsync(
                        portalConnection,
                        portal.PortalId,
                        facilityId,
                        patient.Id,
                        provider.Id,
                        appointment.Id,
                        cancellationToken),
                    await EnsureBillAsync(
                        portalConnection,
                        portal.PortalId,
                        facilityId,
                        patient.Id,
                        encounter.Id,
                        identity,
                        cancellationToken));
            }
        }

        _logger.LogInformation(
            "Development demo-data seed complete: {CreatedCount} synthetic records added across {FacilityCount} facilities.",
            createdCount,
            facilityCount);
    }

    private static async Task<SeededEntity> EnsurePatientAsync(
        MySqlConnection connection,
        long portalId,
        long facilityId,
        string identity,
        CancellationToken cancellationToken)
    {
        var existingId = await FindIdAsync(
            connection,
            "SELECT patient_id FROM patients WHERE medical_record_number = @identity LIMIT 1;",
            cancellationToken,
            ("@identity", identity));
        if (existingId.HasValue)
        {
            return new SeededEntity(existingId.Value, false);
        }

        var id = await InsertAsync(connection, """
            INSERT INTO patients
                (portal_id, facility_id, medical_record_number, first_name, last_name, gender, is_active)
            VALUES
                (@portalId, @facilityId, @identity, 'Demo', 'Patient', 'Unspecified', 1);
            """, cancellationToken,
            ("@portalId", portalId),
            ("@facilityId", facilityId),
            ("@identity", identity));
        return new SeededEntity(id, true);
    }

    private static async Task<SeededEntity> EnsureProviderAsync(
        MySqlConnection connection,
        long portalId,
        long facilityId,
        CancellationToken cancellationToken)
    {
        var email = $"demo-provider-{portalId}-{facilityId}@example.invalid";
        var existingId = await FindIdAsync(
            connection,
            "SELECT provider_id FROM providers WHERE email = @email LIMIT 1;",
            cancellationToken,
            ("@email", email));
        if (existingId.HasValue)
        {
            return new SeededEntity(existingId.Value, false);
        }

        var id = await InsertAsync(connection, """
            INSERT INTO providers
                (portal_id, facility_id, first_name, last_name, specialty, email, is_active)
            VALUES
                (@portalId, @facilityId, 'Demo', 'Provider', 'General Medicine', @email, 1);
            """, cancellationToken,
            ("@portalId", portalId),
            ("@facilityId", facilityId),
            ("@email", email));
        return new SeededEntity(id, true);
    }

    private static async Task<SeededEntity> EnsureAppointmentAsync(
        MySqlConnection connection,
        long portalId,
        long facilityId,
        long patientId,
        long providerId,
        CancellationToken cancellationToken)
    {
        const string reason = "DEMO SAMPLE - routine appointment";
        var existingId = await FindIdAsync(
            connection,
            "SELECT appointment_id FROM appointments WHERE patient_id = @patientId AND reason = @reason LIMIT 1;",
            cancellationToken,
            ("@patientId", patientId),
            ("@reason", reason));
        if (existingId.HasValue)
        {
            return new SeededEntity(existingId.Value, false);
        }

        var id = await InsertAsync(connection, """
            INSERT INTO appointments
                (portal_id, facility_id, patient_id, provider_id, appointment_date, appointment_type, reason, status, notes)
            VALUES
                (@portalId, @facilityId, @patientId, @providerId, CURRENT_TIMESTAMP + INTERVAL 1 DAY,
                 'Follow-up', @reason, 'Scheduled', 'Fictional development sample.');
            """, cancellationToken,
            ("@portalId", portalId),
            ("@facilityId", facilityId),
            ("@patientId", patientId),
            ("@providerId", providerId),
            ("@reason", reason));
        return new SeededEntity(id, true);
    }

    private static async Task<SeededEntity> EnsureMedicationAsync(
        MySqlConnection connection,
        long portalId,
        long patientId,
        long providerId,
        CancellationToken cancellationToken)
    {
        const string medicationName = "Demo medication";
        var existingId = await FindIdAsync(
            connection,
            "SELECT medication_id FROM medications WHERE patient_id = @patientId AND medication_name = @name LIMIT 1;",
            cancellationToken,
            ("@patientId", patientId),
            ("@name", medicationName));
        if (existingId.HasValue)
        {
            return new SeededEntity(existingId.Value, false);
        }

        var id = await InsertAsync(connection, """
            INSERT INTO medications
                (portal_id, patient_id, provider_id, medication_name, strength, dosage_form, dose, route, frequency, start_date, status)
            VALUES
                (@portalId, @patientId, @providerId, @name, 'Sample', 'Tablet', '1 tablet', 'Oral',
                 'Once daily', CURRENT_DATE, 'Active');
            """, cancellationToken,
            ("@portalId", portalId),
            ("@patientId", patientId),
            ("@providerId", providerId),
            ("@name", medicationName));
        return new SeededEntity(id, true);
    }

    private static async Task<SeededEntity> EnsureEncounterAsync(
        MySqlConnection connection,
        long portalId,
        long facilityId,
        long patientId,
        long providerId,
        long appointmentId,
        CancellationToken cancellationToken)
    {
        const string complaint = "DEMO SAMPLE - routine wellness visit";
        var existingId = await FindIdAsync(
            connection,
            "SELECT encounter_id FROM encounters WHERE patient_id = @patientId AND chief_complaint = @complaint LIMIT 1;",
            cancellationToken,
            ("@patientId", patientId),
            ("@complaint", complaint));
        if (existingId.HasValue)
        {
            return new SeededEntity(existingId.Value, false);
        }

        var id = await InsertAsync(connection, """
            INSERT INTO encounters
                (portal_id, facility_id, patient_id, provider_id, appointment_id, encounter_date,
                 chief_complaint, diagnosis, clinical_notes, status)
            VALUES
                (@portalId, @facilityId, @patientId, @providerId, @appointmentId, CURRENT_TIMESTAMP,
                 @complaint, 'Demo diagnosis', 'Fictional development sample only.', 'Open');
            """, cancellationToken,
            ("@portalId", portalId),
            ("@facilityId", facilityId),
            ("@patientId", patientId),
            ("@providerId", providerId),
            ("@appointmentId", appointmentId),
            ("@complaint", complaint));
        return new SeededEntity(id, true);
    }

    private static async Task<SeededEntity> EnsureLabAsync(
        MySqlConnection connection,
        long portalId,
        long facilityId,
        long patientId,
        long providerId,
        long appointmentId,
        CancellationToken cancellationToken)
    {
        const string labName = "Demo panel";
        var existingId = await FindIdAsync(
            connection,
            """
            SELECT lab_id
            FROM labs
            WHERE portal_id = @portalId
              AND facility_id = @facilityId
              AND patient_id = @patientId
              AND lab_name = @name
            LIMIT 1;
            """,
            cancellationToken,
            ("@portalId", portalId),
            ("@facilityId", facilityId),
            ("@patientId", patientId),
            ("@name", labName));
        if (existingId.HasValue)
        {
            return new SeededEntity(existingId.Value, false);
        }

        var id = await InsertAsync(connection, """
            INSERT INTO labs
                (portal_id, facility_id, patient_id, provider_id, appointment_id, lab_name,
                 order_date, result_value, units, reference_range, status, notes)
            VALUES
                (@portalId, @facilityId, @patientId, @providerId, @appointmentId, @name,
                 CURRENT_TIMESTAMP, 'Sample result', 'units', 'Sample range',
                 'Completed', 'Fictional development sample only.');
            """, cancellationToken,
            ("@portalId", portalId),
            ("@facilityId", facilityId),
            ("@patientId", patientId),
            ("@providerId", providerId),
            ("@appointmentId", appointmentId),
            ("@name", labName));
        return new SeededEntity(id, true);
    }

    private static async Task<SeededEntity> EnsureBillAsync(
        MySqlConnection connection,
        long portalId,
        long facilityId,
        long patientId,
        long encounterId,
        string identity,
        CancellationToken cancellationToken)
    {
        var billNumber = $"DEMO-{identity}";
        var existingId = await FindIdAsync(
            connection,
            "SELECT bill_id FROM bills WHERE bill_number = @billNumber LIMIT 1;",
            cancellationToken,
            ("@billNumber", billNumber));
        if (existingId.HasValue)
        {
            return new SeededEntity(existingId.Value, false);
        }

        var id = await InsertAsync(connection, """
            INSERT INTO bills
                (portal_id, facility_id, patient_id, encounter_id, bill_number, subtotal, tax_amount, discount_amount,
                 total_amount, amount_paid, balance_amount, status)
            VALUES
                (@portalId, @facilityId, @patientId, @encounterId, @billNumber, 100.00, 0.00, 0.00,
                 100.00, 0.00, 100.00, 'Pending');
            """, cancellationToken,
            ("@portalId", portalId),
            ("@facilityId", facilityId),
            ("@patientId", patientId),
            ("@encounterId", encounterId),
            ("@billNumber", billNumber));
        return new SeededEntity(id, true);
    }

    private static async Task<long?> FindIdAsync(
        MySqlConnection connection,
        string sql,
        CancellationToken cancellationToken,
        params (string Name, object? Value)[] parameters)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        AddParameters(command, parameters);
        var value = await command.ExecuteScalarAsync(cancellationToken);
        return value is null or DBNull ? null : Convert.ToInt64(value);
    }

    private static async Task<long> InsertAsync(
        MySqlConnection connection,
        string sql,
        CancellationToken cancellationToken,
        params (string Name, object? Value)[] parameters)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        AddParameters(command, parameters);
        await command.ExecuteNonQueryAsync(cancellationToken);
        return command.LastInsertedId;
    }

    private static void AddParameters(
        MySqlCommand command,
        IEnumerable<(string Name, object? Value)> parameters)
    {
        foreach (var (name, value) in parameters)
        {
            command.Parameters.AddWithValue(name, value ?? DBNull.Value);
        }
    }

    private static int CountCreated(params SeededEntity[] entities)
        => entities.Count(entity => entity.Created);

    private sealed record SeededEntity(long Id, bool Created);
}
