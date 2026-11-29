using HospitalManagement.BLL.Interfaces;
using HospitalManagement.DAL.Interfaces;
using HospitalManagement.DTO.Dashboard;

namespace HospitalManagement.BLL.Services;

public interface IDashboardService
{
    Task<DashboardStatsDTO?> GetDashboardAsync(int facilityId);
}

public class DashboardService : IDashboardService
{
    private readonly IDashboardRepository _dashboardRepository;

    public DashboardService(IDashboardRepository dashboardRepository)
    {
        _dashboardRepository = dashboardRepository;
    }

    public async Task<DashboardStatsDTO?> GetDashboardAsync(int facilityId)
    {
        return await _dashboardRepository.GetDashboardDataAsync(facilityId);
    }
}