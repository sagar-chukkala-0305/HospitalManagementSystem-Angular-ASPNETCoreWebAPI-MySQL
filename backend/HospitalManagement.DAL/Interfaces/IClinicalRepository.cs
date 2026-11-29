using HospitalManagement.DTO.Dashboard;

namespace HospitalManagement.DAL.Interfaces;

public interface IClinicalRepository
{
    Task<DashboardStatsDTO> GetDashboardAsync(long? portalId, long? facilityId, CancellationToken cancellationToken);
}
