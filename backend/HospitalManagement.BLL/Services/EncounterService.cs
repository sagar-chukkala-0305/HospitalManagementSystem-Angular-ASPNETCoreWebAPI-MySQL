using HospitalManagement.BLL.Interfaces;
using HospitalManagement.DAL.Interfaces;
using HospitalManagement.DTO.Common;
using HospitalManagement.DTO.Encounter;

namespace HospitalManagement.BLL.Services;

public sealed class EncounterService : IEncounterService
{
    private readonly IEncounterRepository _encounterRepository;

    public EncounterService(IEncounterRepository encounterRepository)
    {
        _encounterRepository = encounterRepository;
    }

    public Task<ApiResponse<EncounterListResponseDTO>> GetEncountersAsync(
        EncounterListRequestDTO request,
        CancellationToken cancellationToken)
        => _encounterRepository.GetEncountersAsync(request, cancellationToken);

    public Task<ApiResponse<EncounterDTO>> GetEncounterByIdAsync(
        long encounterId,
        long portalId,
        long facilityId,
        CancellationToken cancellationToken)
        => _encounterRepository.GetEncounterByIdAsync(
            encounterId, portalId, facilityId, cancellationToken);

    public Task<ApiResponse<EncounterDTO>> CreateEncounterAsync(
        EncounterWriteRequestDTO request,
        CancellationToken cancellationToken)
        => _encounterRepository.CreateEncounterAsync(request, cancellationToken);

    public Task<ApiResponse<EncounterDTO>> UpdateEncounterAsync(
        long encounterId,
        EncounterWriteRequestDTO request,
        CancellationToken cancellationToken)
        => _encounterRepository.UpdateEncounterAsync(
            encounterId, request, cancellationToken);

    public Task<ApiResponse<EncounterDTO>> VoidEncounterAsync(
        long encounterId,
        long portalId,
        long facilityId,
        CancellationToken cancellationToken)
        => _encounterRepository.VoidEncounterAsync(
            encounterId, portalId, facilityId, cancellationToken);
}
