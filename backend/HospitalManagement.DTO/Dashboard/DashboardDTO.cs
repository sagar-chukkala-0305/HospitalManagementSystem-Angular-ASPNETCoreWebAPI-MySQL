namespace HospitalManagement.DTO.Dashboard;

public class DashboardStatsDTO
{
    public int? TotalPatients { get; set; }
    public int? TotalProviders { get; set; }
    public int? TotalAppointments { get; set; }
    public int? TodaysAppointments { get; set; }
    public int? TotalEncounters { get; set; }
    public int? PendingLabs { get; set; }
    public decimal? OutstandingBalance { get; set; }
}

public class AppointmentChartDTO
{
    public string Date { get; set; } = string.Empty;
    public int Count { get; set; }
}