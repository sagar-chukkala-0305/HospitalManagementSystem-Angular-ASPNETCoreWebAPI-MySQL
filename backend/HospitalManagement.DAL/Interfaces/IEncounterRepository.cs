using HospitalManagement.DTO.Common;
using HospitalManagement.DTO.Encounter;

namespace HospitalManagement.DAL.Interfaces;

public interface IEncounterRepository
{
    Task<ApiResponse<EncounterListResponseDTO>> GetEncountersAsync(
        EncounterListRequestDTO request,
        CancellationToken cancellationToken);

    Task<ApiResponse<EncounterDTO>> GetEncounterByIdAsync(
        long encounterId,
        long portalId,
        long facilityId,
        CancellationToken cancellationToken);

    Task<ApiResponse<EncounterDTO>> CreateEncounterAsync(
        EncounterWriteRequestDTO request,
        CancellationToken cancellationToken);

    Task<ApiResponse<EncounterDTO>> UpdateEncounterAsync(
        long encounterId,
        EncounterWriteRequestDTO request,
        CancellationToken cancellationToken);

    Task<ApiResponse<EncounterDTO>> VoidEncounterAsync(
        long encounterId,
        long portalId,
        long facilityId,
        CancellationToken cancellationToken);
}
