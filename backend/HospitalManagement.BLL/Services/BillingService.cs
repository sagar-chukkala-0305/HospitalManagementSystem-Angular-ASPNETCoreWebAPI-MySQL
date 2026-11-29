using HospitalManagement.BLL.Interfaces;
using HospitalManagement.DAL.Interfaces;
using HospitalManagement.DTO.Billing;
using HospitalManagement.DTO.Common;

namespace HospitalManagement.BLL.Services;

public sealed class BillingService : IBillingService
{
    private readonly IBillingRepository _billingRepository;

    public BillingService(IBillingRepository billingRepository)
    {
        _billingRepository = billingRepository;
    }

    public Task<ApiResponse<BillingListResponseDTO>> GetBillsAsync(
        BillingListRequestDTO request,
        CancellationToken cancellationToken)
        => _billingRepository.GetBillsAsync(request, cancellationToken);

    public Task<ApiResponse<BillingDTO>> GetBillByIdAsync(
        long billId,
        long portalId,
        long facilityId,
        CancellationToken cancellationToken)
        => _billingRepository.GetBillByIdAsync(billId, portalId, facilityId, cancellationToken);

    public Task<ApiResponse<BillingOptionsDTO>> GetOptionsAsync(
        long portalId,
        long facilityId,
        CancellationToken cancellationToken)
        => _billingRepository.GetOptionsAsync(portalId, facilityId, cancellationToken);

    public Task<ApiResponse<BillingDTO>> CreateBillAsync(
        BillingWriteRequestDTO request,
        CancellationToken cancellationToken)
        => _billingRepository.CreateBillAsync(request, cancellationToken);

    public Task<ApiResponse<BillingDTO>> UpdateBillAsync(
        long billId,
        BillingWriteRequestDTO request,
        CancellationToken cancellationToken)
        => _billingRepository.UpdateBillAsync(billId, request, cancellationToken);

    public Task<ApiResponse<BillingDTO>> CancelBillAsync(
        long billId,
        long portalId,
        long facilityId,
        CancellationToken cancellationToken)
        => _billingRepository.CancelBillAsync(billId, portalId, facilityId, cancellationToken);
}
