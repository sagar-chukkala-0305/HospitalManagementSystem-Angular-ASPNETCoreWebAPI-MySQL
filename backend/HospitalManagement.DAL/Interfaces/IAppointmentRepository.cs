using HospitalManagement.DTO.Appointment;
using HospitalManagement.DTO.Common;

namespace HospitalManagement.DAL.Interfaces;

public interface IAppointmentRepository
{
    Task<ApiResponse<AppointmentListResponseDTO>> GetAppointmentsAsync(
        AppointmentListRequestDTO request,
        CancellationToken cancellationToken);
    Task<ApiResponse<AppointmentDTO>> CreateAppointmentAsync(
        AppointmentWriteRequestDTO request,
        CancellationToken cancellationToken);
    Task<ApiResponse<AppointmentDTO>> GetAppointmentByIdAsync(
        long appointmentId,
        long portalId,
        long facilityId,
        CancellationToken cancellationToken);
    Task<ApiResponse<AppointmentDTO>> UpdateAppointmentAsync(
        long appointmentId,
        AppointmentWriteRequestDTO request,
        CancellationToken cancellationToken);
    Task<ApiResponse<AppointmentDTO>> CancelAppointmentAsync(
        long appointmentId,
        long portalId,
        long facilityId,
        CancellationToken cancellationToken);
}
