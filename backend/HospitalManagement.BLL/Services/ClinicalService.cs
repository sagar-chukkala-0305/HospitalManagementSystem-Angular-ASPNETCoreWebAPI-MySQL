using HospitalManagement.BLL.Interfaces;
using HospitalManagement.DAL.Interfaces;
using HospitalManagement.DTO.Dashboard;

namespace HospitalManagement.BLL.Services;

public sealed class ClinicalService : IClinicalService
{
    private readonly IClinicalRepository _clinicalRepository;

    public ClinicalService(IClinicalRepository clinicalRepository)
    {
        _clinicalRepository = clinicalRepository;
    }

    public Task<DashboardStatsDTO> GetDashboardAsync(
        long? portalId,
        long? facilityId,
        CancellationToken cancellationToken)
        => _clinicalRepository.GetDashboardAsync(portalId, facilityId, cancellationToken);
}
