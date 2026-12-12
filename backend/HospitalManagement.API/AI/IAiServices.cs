using Microsoft.AspNetCore.Http;
using System.Text.Json;

namespace HospitalManagement.API.AI;

public interface IOpenAiAiService
{
    Task<string> ChatAsync(IReadOnlyList<AiChatMessage> messages, CancellationToken cancellationToken);
    Task<string> GenerateVideoPromptAsync(string prompt, CancellationToken cancellationToken);
    Task<string> GenerateImageAsync(string prompt, CancellationToken cancellationToken);
    Task<IReadOnlyList<float[]>> CreateEmbeddingsAsync(IReadOnlyList<string> inputs, CancellationToken cancellationToken);
    Task<string> ExtractTextFromImageAsync(byte[] imageBytes, string mediaType, CancellationToken cancellationToken);
    Task<string> AnswerFromDocumentsAsync(string question, IReadOnlyList<string> documentExcerpts, CancellationToken cancellationToken);
    Task<string> TranscribeAudioAsync(IFormFile file, CancellationToken cancellationToken);
}

public interface IHospitalDataChatService
{
    AiHospitalDataQuery? Parse(string message);
    Task<AiChatResponse> ExecuteAsync(
        AiHospitalDataQuery query,
        long userId,
        long portalId,
        long facilityId,
        long? patientId,
        CancellationToken cancellationToken);
}

public interface IHospitalActionService
{
    Task<AiActionPreview> PreviewAsync(
        AiActionRequest request,
        long userId,
        CancellationToken cancellationToken);
    AiActionRequest? GetPending(Guid actionId, long userId);
    bool Consume(Guid actionId, long userId);
    Task<AiActionExecutionResponse> ExecuteAsync(
        AiActionRequest request,
        long userId,
        CancellationToken cancellationToken);
}

/// <summary>Text and optional facility-scoped records returned by the AI assistant.</summary>
public sealed record AiChatResponse(
    string Answer,
    IReadOnlyList<object>? Records = null,
    int? TotalCount = null,
    string? Resource = null);

/// <summary>Proposed write to a facility-scoped hospital resource.</summary>
public sealed record AiActionRequest
{
    public required string Resource { get; init; }
    public required string Action { get; init; }
    public long PortalId { get; init; }
    public long FacilityId { get; init; }
    public long? RecordId { get; init; }
    public JsonElement? Fields { get; init; }
}

/// <summary>Short-lived preview that must be explicitly confirmed before execution.</summary>
public sealed record AiActionPreview(
    Guid ActionId,
    string Resource,
    string Action,
    long? RecordId,
    JsonElement? Fields,
    DateTimeOffset ExpiresAt);

/// <summary>Confirmation result for an AI-proposed write.</summary>
public sealed record AiActionExecutionResponse(string Message, long? RecordId);

public interface IQdrantDocumentService
{
    Task<AiDocumentResponse> AddAsync(long ownerUserId, IFormFile file, CancellationToken cancellationToken);
    Task<IReadOnlyList<AiDocumentSummary>> ListAsync(long ownerUserId, CancellationToken cancellationToken);
    Task<string> AskAsync(long ownerUserId, string question, CancellationToken cancellationToken);
    Task DeleteAsync(long ownerUserId, Guid documentId, CancellationToken cancellationToken);
}

public interface IGoogleVideoService
{
    Task<Guid> GenerateAsync(long ownerUserId, string prompt, CancellationToken cancellationToken);
    string? GetVideoPath(long ownerUserId, Guid videoId);
}
