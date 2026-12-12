using System.Security.Claims;
using System.ComponentModel.DataAnnotations;
using HospitalManagement.API.AI;
using HospitalManagement.BLL.Interfaces;
using HospitalManagement.DTO.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HospitalManagement.API.Controllers;

[ApiController]
[Authorize]
[Route("api/ai")]
public sealed class AiController(
    IOpenAiAiService openAiAiService,
    IHospitalDataChatService hospitalDataChatService,
    IHospitalActionService hospitalActionService,
    IUserService userService,
    IQdrantDocumentService documentService,
    IGoogleVideoService videoService) : AdministrationControllerBase
{
    [HttpPost("chat")]
    [ProducesResponseType<AiChatResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<AiChatResponse>> Chat(
        [FromBody] AiChatRequest request,
        CancellationToken cancellationToken)
    {
        if (request.Messages is null
            || request.Messages.Count is < 1 or > 20
            || request.Messages.Any(message =>
                message.Role is not ("user" or "assistant")
                || string.IsNullOrWhiteSpace(message.Content)
                || message.Content.Length > 4000))
        {
            return BadRequest(new ProblemDetails
            {
                Title = "Invalid chat history",
                Detail = "Provide 1 to 20 user/assistant messages, each no longer than 4,000 characters."
            });
        }

        if (request.Messages[^1].Role != "user")
        {
            return BadRequest(new ProblemDetails
            {
                Title = "A user message is required",
                Detail = "The last message in the chat history must be from the user."
            });
        }

        var latestMessage = request.Messages[^1].Content;
        var dataQuery = hospitalDataChatService.Parse(latestMessage);
        if (dataQuery is not null)
        {
            if (dataQuery.IsMutationIntent)
            {
                return BadRequest(new ProblemDetails
                {
                    Title = "A confirmed action is required",
                    Detail = "Use the AI action preview and confirm workflow to make a database change."
                });
            }
            if (!dataQuery.IsSupportedResource)
            {
                return BadRequest(new ProblemDetails
                {
                    Title = "This resource is not available in AI chat",
                    Detail = "Use the existing authorized module screen. This request was not sent to an AI provider."
                });
            }

            if (request.PortalId <= 0
                || request.FacilityId <= 0
                || !HasPermission(dataQuery.Resource, "view", request.PortalId)
                || !HasPortalAccess(request.PortalId)
                || !HasFacilityAccess(request.FacilityId)
                || CurrentUserId is not long userId
                || !await userService.SelectFacilityAsync(
                    userId,
                    new SelectFacilityRequestDTO
                    {
                        PortalId = request.PortalId,
                        FacilityId = request.FacilityId
                    },
                    cancellationToken))
            {
                return Forbid();
            }

            long? patientId = null;
            if (IsPatientRole)
            {
                if (dataQuery.Resource != "patients")
                {
                    return Forbid();
                }

                var patientAccount = GetPatientAccount(request.PortalId);
                if (!patientAccount.HasValue || patientAccount.Value.FacilityId != request.FacilityId)
                {
                    return Forbid();
                }

                patientId = patientAccount.Value.PatientId;
            }

            return Ok(await hospitalDataChatService.ExecuteAsync(
                dataQuery,
                userId,
                request.PortalId,
                request.FacilityId,
                patientId,
                cancellationToken));
        }

        var answer = await openAiAiService.ChatAsync(
            [request.Messages[^1]],
            cancellationToken);
        return Ok(new AiChatResponse(answer));
    }

    [HttpPost("actions/preview")]
    [ProducesResponseType<AiActionPreview>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<AiActionPreview>> PreviewAction(
        [FromBody] AiActionRequest request,
        CancellationToken cancellationToken)
    {
        if (IsPatientRole
            || CurrentUserId is not long userId
            || !await HasActionAccessAsync(request, request.Action, cancellationToken))
        {
            return Forbid();
        }

        return Ok(await hospitalActionService.PreviewAsync(request, userId, cancellationToken));
    }

    [HttpPost("actions/{actionId:guid}/confirm")]
    [ProducesResponseType<AiActionExecutionResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AiActionExecutionResponse>> ConfirmAction(
        Guid actionId,
        CancellationToken cancellationToken)
    {
        if (CurrentUserId is not long userId)
        {
            return Unauthorized();
        }

        var request = hospitalActionService.GetPending(actionId, userId);
        if (request is null)
        {
            return NotFound(new ProblemDetails
            {
                Title = "Action preview expired",
                Detail = "Create a new preview before confirming this change."
            });
        }
        if (IsPatientRole || !await HasActionAccessAsync(request, request.Action, cancellationToken))
        {
            return Forbid();
        }
        if (!hospitalActionService.Consume(actionId, userId))
        {
            return Conflict(new ProblemDetails
            {
                Title = "Action preview already used",
                Detail = "Create a new preview before confirming this change."
            });
        }

        return Ok(await hospitalActionService.ExecuteAsync(request, userId, cancellationToken));
    }

    [HttpPost("transcribe")]
    [RequestSizeLimit(26 * 1024 * 1024)]
    [ProducesResponseType<AiTranscriptionResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<AiTranscriptionResponse>> Transcribe(
        [FromForm, Required] IFormFile? file,
        CancellationToken cancellationToken)
    {
        if (file is null)
        {
            return BadRequest(new ProblemDetails { Title = "Audio file is required." });
        }

        var transcript = await openAiAiService.TranscribeAudioAsync(file, cancellationToken);
        return Ok(new AiTranscriptionResponse(transcript));
    }

    [HttpGet("documents")]
    [ProducesResponseType<IReadOnlyList<AiDocumentSummary>>(StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<AiDocumentSummary>>> ListDocuments(
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized();
        }

        return Ok(await documentService.ListAsync(userId, cancellationToken));
    }

    [HttpPost("documents")]
    [RequestSizeLimit(10 * 1024 * 1024)]
    [ProducesResponseType<AiDocumentResponse>(StatusCodes.Status201Created)]
    public async Task<ActionResult<AiDocumentResponse>> UploadDocument(
        [FromForm, Required] IFormFile? file,
        CancellationToken cancellationToken)
    {
        if (file is null)
        {
            return BadRequest(new ProblemDetails { Title = "Document file is required." });
        }
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized();
        }

        var document = await documentService.AddAsync(userId, file, cancellationToken);
        return CreatedAtAction(nameof(ListDocuments), routeValues: null, value: document);
    }

    [HttpDelete("documents/{documentId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteDocument(Guid documentId, CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized();
        }

        await documentService.DeleteAsync(userId, documentId, cancellationToken);
        return NoContent();
    }

    [HttpPost("documents/ask")]
    [ProducesResponseType<AiChatResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<AiChatResponse>> AskDocuments(
        [FromBody] AiDocumentQuestionRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized();
        }

        var answer = await documentService.AskAsync(userId, request.Question, cancellationToken);
        return Ok(new AiChatResponse(answer));
    }

    [HttpPost("videos")]
    [ProducesResponseType<AiVideoResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<AiVideoResponse>> GenerateVideo(
        [FromBody] AiVideoRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized();
        }

        var safePrompt = await openAiAiService.GenerateVideoPromptAsync(
            request.Prompt,
            cancellationToken);
        var videoId = await videoService.GenerateAsync(userId, safePrompt, cancellationToken);
        return Ok(new AiVideoResponse(videoId, Url.ActionLink(nameof(DownloadVideo), values: new { videoId })));
    }

    [HttpGet("videos/{videoId:guid}")]
    public IActionResult DownloadVideo(Guid videoId)
    {
        if (!TryGetUserId(out var userId))
        {
            return Unauthorized();
        }

        var path = videoService.GetVideoPath(userId, videoId);
        return path is null ? NotFound() : PhysicalFile(path, "video/mp4", $"hospital-demo-{videoId:N}.mp4");
    }

    [HttpPost("images")]
    [ProducesResponseType<AiImageResponse>(StatusCodes.Status200OK)]
    public async Task<ActionResult<AiImageResponse>> GenerateImage(
        [FromBody] AiImageRequest request,
        CancellationToken cancellationToken)
    {
        var image = await openAiAiService.GenerateImageAsync(request.Prompt, cancellationToken);
        return Ok(new AiImageResponse { DataUrl = image });
    }

    private bool TryGetUserId(out long userId)
        => long.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out userId);

    private async Task<bool> HasActionAccessAsync(
        AiActionRequest request,
        string action,
        CancellationToken cancellationToken)
    {
        if (request.PortalId <= 0
            || request.FacilityId <= 0
            || !HasPermission(request.Resource, action, request.PortalId)
            || !HasPortalAccess(request.PortalId)
            || !HasFacilityAccess(request.FacilityId)
            || CurrentUserId is not long userId)
        {
            return false;
        }

        return await userService.SelectFacilityAsync(
            userId,
            new SelectFacilityRequestDTO
            {
                PortalId = request.PortalId,
                FacilityId = request.FacilityId
            },
            cancellationToken);
    }
}

/// <summary>Chat history for one AI response. Only user and assistant messages are accepted.</summary>
public sealed record AiChatRequest
{
    [Required]
    public required IReadOnlyList<AiChatMessage> Messages { get; init; }

    public long PortalId { get; init; }

    public long FacilityId { get; init; }
}

/// <summary>Text transcribed from an audio recording.</summary>
public sealed record AiTranscriptionResponse(string Transcript);

/// <summary>Question to answer using the authenticated user's indexed demo documents.</summary>
public sealed record AiDocumentQuestionRequest
{
    [Required, MinLength(1), MaxLength(2000)]
    public required string Question { get; init; }
}

/// <summary>Request to generate a fictional video.</summary>
public sealed record AiVideoRequest
{
    [Required, MinLength(1), MaxLength(2000)]
    public required string Prompt { get; init; }
}

/// <summary>Identifier and download URL for a generated video.</summary>
public sealed record AiVideoResponse(Guid VideoId, string? DownloadUrl);

/// <summary>Request to generate an image from a synthetic, non-identifying prompt.</summary>
public sealed record AiImageRequest
{
    /// <summary>Describes the fictional image to create.</summary>
    [Required, MinLength(1), MaxLength(2000)]
    public required string Prompt { get; init; }
}

/// <summary>Image generated by the configured image provider.</summary>
public sealed record AiImageResponse
{
    /// <summary>PNG data URL for the generated image.</summary>
    public required string DataUrl { get; init; }
}
