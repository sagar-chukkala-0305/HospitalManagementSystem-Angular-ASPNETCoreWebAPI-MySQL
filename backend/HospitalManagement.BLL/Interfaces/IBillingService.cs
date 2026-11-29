using HospitalManagement.DTO.Billing;
using HospitalManagement.DTO.Common;

namespace HospitalManagement.BLL.Interfaces;

public interface IBillingService
{
    Task<ApiResponse<BillingListResponseDTO>> GetBillsAsync(
        BillingListRequestDTO request,
        CancellationToken cancellationToken);

    Task<ApiResponse<BillingDTO>> GetBillByIdAsync(
        long billId,
        long portalId,
        long facilityId,
        CancellationToken cancellationToken);

    Task<ApiResponse<BillingOptionsDTO>> GetOptionsAsync(
        long portalId,
        long facilityId,
        CancellationToken cancellationToken);

    Task<ApiResponse<BillingDTO>> CreateBillAsync(
        BillingWriteRequestDTO request,
        CancellationToken cancellationToken);

    Task<ApiResponse<BillingDTO>> UpdateBillAsync(
        long billId,
        BillingWriteRequestDTO request,
        CancellationToken cancellationToken);

    Task<ApiResponse<BillingDTO>> CancelBillAsync(
        long billId,
        long portalId,
        long facilityId,
        CancellationToken cancellationToken);
}
