using HospitalManagement.DTO.Common;
using HospitalManagement.DTO.Dashboard;

namespace HospitalManagement.DAL.Interfaces;

public interface IDashboardRepository
{
    Task<DashboardStatsDTO?> GetDashboardDataAsync(int facilityId);
}