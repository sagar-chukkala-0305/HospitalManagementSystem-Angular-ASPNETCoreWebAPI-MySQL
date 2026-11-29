using HospitalManagement.BLL.Interfaces;
using HospitalManagement.DAL.Interfaces;
using HospitalManagement.DTO.Appointment;
using HospitalManagement.DTO.Common;

namespace HospitalManagement.BLL.Services;

public sealed class AppointmentService : IAppointmentService
{
    private readonly IAppointmentRepository _appointmentRepository;

    public AppointmentService(IAppointmentRepository appointmentRepository)
    {
        _appointmentRepository = appointmentRepository;
    }

    public Task<ApiResponse<AppointmentListResponseDTO>> GetAppointmentsAsync(
        AppointmentListRequestDTO request,
        CancellationToken cancellationToken)
        => _appointmentRepository.GetAppointmentsAsync(request, cancellationToken);

    public Task<ApiResponse<AppointmentDTO>> CreateAppointmentAsync(
        AppointmentWriteRequestDTO request,
        CancellationToken cancellationToken)
        => _appointmentRepository.CreateAppointmentAsync(request, cancellationToken);

    public Task<ApiResponse<AppointmentDTO>> GetAppointmentByIdAsync(
        long appointmentId,
        long portalId,
        long facilityId,
        CancellationToken cancellationToken)
        => _appointmentRepository.GetAppointmentByIdAsync(
            appointmentId, portalId, facilityId, cancellationToken);

    public Task<ApiResponse<AppointmentDTO>> UpdateAppointmentAsync(
        long appointmentId,
        AppointmentWriteRequestDTO request,
        CancellationToken cancellationToken)
        => _appointmentRepository.UpdateAppointmentAsync(
            appointmentId, request, cancellationToken);

    public Task<ApiResponse<AppointmentDTO>> CancelAppointmentAsync(
        long appointmentId,
        long portalId,
        long facilityId,
        CancellationToken cancellationToken)
        => _appointmentRepository.CancelAppointmentAsync(
            appointmentId, portalId, facilityId, cancellationToken);
}
