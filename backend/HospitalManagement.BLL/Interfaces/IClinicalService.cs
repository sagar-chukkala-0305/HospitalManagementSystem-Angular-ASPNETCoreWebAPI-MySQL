using HospitalManagement.DTO.Dashboard;

namespace HospitalManagement.BLL.Interfaces;

public interface IClinicalService
{
    Task<DashboardStatsDTO> GetDashboardAsync(long? portalId, long? facilityId, CancellationToken cancellationToken);
}
