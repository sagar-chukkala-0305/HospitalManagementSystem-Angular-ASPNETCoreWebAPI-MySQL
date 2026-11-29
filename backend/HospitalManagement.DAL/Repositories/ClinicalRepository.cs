using HospitalManagement.DAL.Database;
using HospitalManagement.DAL.Interfaces;
using HospitalManagement.DTO.Dashboard;

namespace HospitalManagement.DAL.Repositories;

public sealed class ClinicalRepository : IClinicalRepository
{
    private readonly AdminDbContext _database;

    public ClinicalRepository(AdminDbContext database)
    {
        _database = database;
    }

    public async Task<DashboardStatsDTO> GetDashboardAsync(
        long? portalId,
        long? facilityId,
        CancellationToken cancellationToken)
    {
        using var connection = await OpenPortalConnectionAsync(portalId, cancellationToken);
        using var command = connection.CreateCommand();
        command.CommandText = """
            SELECT
                (SELECT COUNT(*) FROM patients WHERE is_active = 1 AND (@facilityId IS NULL OR facility_id = @facilityId)) AS total_patients,
                (SELECT COUNT(*) FROM providers WHERE is_active = 1 AND (@facilityId IS NULL OR facility_id = @facilityId)) AS total_providers,
                (SELECT COUNT(*) FROM appointments WHERE (@facilityId IS NULL OR facility_id = @facilityId)) AS total_appointments,
                (SELECT COUNT(*) FROM appointments
                 WHERE appointment_date >= CURRENT_DATE
                   AND appointment_date < CURRENT_DATE + INTERVAL 1 DAY
                   AND (@facilityId IS NULL OR facility_id = @facilityId)) AS todays_appointments,
                (SELECT COUNT(*) FROM encounters
                 WHERE (@facilityId IS NULL OR facility_id = @facilityId)) AS total_encounters,
                (SELECT COUNT(*) FROM labs l
                 INNER JOIN patients p ON p.patient_id = l.patient_id
                 WHERE l.status IN ('Ordered', 'Collected')
                   AND (@facilityId IS NULL OR p.facility_id = @facilityId)) AS pending_labs,
                (SELECT COALESCE(SUM(balance_amount), 0) FROM bills
                 WHERE status NOT IN ('Paid', 'Cancelled')
                   AND (@facilityId IS NULL OR facility_id = @facilityId)) AS outstanding_balance;
            """;
        command.Parameters.AddWithValue("@facilityId", facilityId.HasValue ? facilityId.Value : DBNull.Value);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            throw new InvalidOperationException("Dashboard data could not be loaded.");
        }

        return new DashboardStatsDTO
        {
            TotalPatients = reader.GetInt32(reader.GetOrdinal("total_patients")),
            TotalProviders = reader.GetInt32(reader.GetOrdinal("total_providers")),
            TotalAppointments = reader.GetInt32(reader.GetOrdinal("total_appointments")),
            TodaysAppointments = reader.GetInt32(reader.GetOrdinal("todays_appointments")),
            TotalEncounters = reader.GetInt32(reader.GetOrdinal("total_encounters")),
            PendingLabs = reader.GetInt32(reader.GetOrdinal("pending_labs")),
            OutstandingBalance = reader.GetDecimal(reader.GetOrdinal("outstanding_balance"))
        };
    }

    private Task<MySql.Data.MySqlClient.MySqlConnection> OpenPortalConnectionAsync(
        long? portalId,
        CancellationToken cancellationToken)
        => portalId.HasValue
            ? _database.OpenPortalConnectionAsync(portalId, cancellationToken)
            : throw new InvalidOperationException("A portal ID is required to load the dashboard.");

}
