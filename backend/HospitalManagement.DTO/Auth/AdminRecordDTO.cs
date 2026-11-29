using System.Text.Json;

namespace HospitalManagement.DTO.Auth;

public sealed record AdminRecordDTO(long Id, IReadOnlyDictionary<string, object?> Fields);

public sealed class AdminRecordRequestDTO
{
    public Dictionary<string, JsonElement> Fields { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}
