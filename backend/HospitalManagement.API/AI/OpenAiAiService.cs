using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Http;

namespace HospitalManagement.API.AI;

public sealed class OpenAiAiService(HttpClient httpClient, IConfiguration configuration) : IOpenAiAiService
{
    private const string ResponsesEndpoint = "https://api.openai.com/v1/responses";
    private const string SafetyInstructions =
        "You are a hospital-management demo assistant. Do not diagnose, prescribe, or make clinical decisions. " +
        "Only use synthetic demo data returned by the available tools. Never claim access to actual hospital records. " +
        "Remind users not to enter real patient identifiers or clinical records.";

    public async Task<string> ChatAsync(
        IReadOnlyList<AiChatMessage> messages,
        CancellationToken cancellationToken)
    {
        var input = new JsonArray();
        foreach (var message in messages)
        {
            input.Add(new JsonObject
            {
                ["role"] = message.Role,
                ["content"] = message.Content
            });
        }

        var requestBody = new JsonObject
        {
            ["model"] = configuration["OpenAI:ChatModel"] ?? "gpt-6.2-astra",
            ["instructions"] = SafetyInstructions,
            ["input"] = input,
            ["tools"] = CreateFunctionTools(),
            ["store"] = false
        };

        var response = await SendResponsesRequestAsync(requestBody, cancellationToken);
        for (var turn = 0; turn < 4; turn++)
        {
            var output = response["output"]?.AsArray()
                ?? throw new AiProviderException("OpenAI", (int?)null);
            var calls = output
                .Where(item => item?["type"]?.GetValue<string>() == "function_call")
                .ToArray();

            if (calls.Length == 0)
            {
                return ReadOutputText(output);
            }

            var nextInput = new JsonArray();
            foreach (var item in output)
            {
                nextInput.Add(item?.DeepClone());
            }

            foreach (var call in calls)
            {
                var name = call?["name"]?.GetValue<string>()
                    ?? throw new AiProviderException("OpenAI", (int?)null);
                var callId = call?["call_id"]?.GetValue<string>()
                    ?? throw new AiProviderException("OpenAI", (int?)null);
                var arguments = call?["arguments"]?.GetValue<string>() ?? "{}";
                using var document = JsonDocument.Parse(arguments);
                var toolOutput = HospitalDemoTools.ExecuteOpenAiTool(name, document.RootElement);

                nextInput.Add(new JsonObject
                {
                    ["type"] = "function_call_output",
                    ["call_id"] = callId,
                    ["output"] = toolOutput
                });
            }

            requestBody["input"] = nextInput;
            response = await SendResponsesRequestAsync(requestBody, cancellationToken);
        }

        throw new AiProviderException("OpenAI", (int?)null);
    }

    public async Task<string> GenerateVideoPromptAsync(
        string prompt,
        CancellationToken cancellationToken)
    {
        var requestBody = new JsonObject
        {
            ["model"] = configuration["OpenAI:ChatModel"] ?? "gpt-6.2-astra",
            ["instructions"] =
                "Rewrite the user's synthetic, non-identifying idea as a concise visual video-generation prompt. " +
                "Use fictional people only. Do not include medical advice, patient information, or real names.",
            ["input"] = prompt,
            ["store"] = false
        };

        var response = await SendResponsesRequestAsync(requestBody, cancellationToken);
        return ReadOutputText(response["output"]?.AsArray()
            ?? throw new AiProviderException("OpenAI", (int?)null));
    }

    public async Task<string> GenerateImageAsync(
        string prompt,
        CancellationToken cancellationToken)
    {
        var requestBody = new JsonObject
        {
            ["model"] = configuration["OpenAI:ImageModel"] ?? "gpt-image-2.6-flare",
            ["prompt"] = prompt,
            ["size"] = "1024x1024",
            ["quality"] = "medium",
            ["output_format"] = "png",
            ["n"] = 1
        };
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            "https://api.openai.com/v1/images/generations");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", GetApiKey());
        request.Content = JsonContent.Create(requestBody);

        using var response = await httpClient.SendAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken);
        var content = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new AiProviderException("OpenAI image generation", (int)response.StatusCode);
        }

        var imageData = JsonNode.Parse(content)?["data"]?.AsArray()
            .FirstOrDefault()?["b64_json"]?.GetValue<string>();
        return string.IsNullOrWhiteSpace(imageData)
            ? throw new AiProviderException("OpenAI image generation", (int?)null)
            : $"data:image/png;base64,{imageData}";
    }

    public async Task<IReadOnlyList<float[]>> CreateEmbeddingsAsync(
        IReadOnlyList<string> inputs,
        CancellationToken cancellationToken)
    {
        var apiKey = GetApiKey();
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.openai.com/v1/embeddings");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        request.Content = JsonContent.Create(new
        {
            model = configuration["OpenAI:EmbeddingModel"] ?? "text-embedding-3-small",
            input = inputs
        });

        using var response = await httpClient.SendAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken);
        var content = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new AiProviderException("OpenAI", (int)response.StatusCode);
        }

        var root = JsonNode.Parse(content);
        var data = root?["data"]?.AsArray()
            ?? throw new AiProviderException("OpenAI", (int?)null);
        return data
            .OrderBy(item => item?["index"]?.GetValue<int>() ?? 0)
            .Select(item => item?["embedding"]?.AsArray()
                .Select(value => value?.GetValue<float>() ?? 0)
                .ToArray() ?? throw new AiProviderException("OpenAI", (int?)null))
            .ToArray();
    }

    public async Task<string> ExtractTextFromImageAsync(
        byte[] imageBytes,
        string mediaType,
        CancellationToken cancellationToken)
    {
        var imageData = $"data:{mediaType};base64,{Convert.ToBase64String(imageBytes)}";
        var content = new JsonArray
        {
            new JsonObject
            {
                ["type"] = "input_text",
                ["text"] = "Transcribe the visible text exactly. Do not infer missing text or explain it."
            },
            new JsonObject
            {
                ["type"] = "input_image",
                ["image_url"] = imageData
            }
        };
        var requestBody = new JsonObject
        {
            ["model"] = configuration["OpenAI:ChatModel"] ?? "gpt-6.2-astra",
            ["instructions"] = "Return only the text visibly present in this synthetic demo image.",
            ["input"] = new JsonArray
            {
                new JsonObject
                {
                    ["role"] = "user",
                    ["content"] = content
                }
            },
            ["store"] = false
        };

        var response = await SendResponsesRequestAsync(requestBody, cancellationToken);
        return ReadOutputText(response["output"]?.AsArray()
            ?? throw new AiProviderException("OpenAI", (int?)null));
    }

    public async Task<string> AnswerFromDocumentsAsync(
        string question,
        IReadOnlyList<string> documentExcerpts,
        CancellationToken cancellationToken)
    {
        var context = string.Join("\n\n---\n\n", documentExcerpts);
        var requestBody = new JsonObject
        {
            ["model"] = configuration["OpenAI:ChatModel"] ?? "gpt-6.2-astra",
            ["instructions"] =
                "Answer only using the supplied synthetic document excerpts. If they do not contain the answer, say so. " +
                "Cite the document titles included in the excerpts. Do not diagnose or prescribe.",
            ["input"] = $"Synthetic document excerpts:\n{context}\n\nQuestion: {question}",
            ["store"] = false
        };

        var response = await SendResponsesRequestAsync(requestBody, cancellationToken);
        return ReadOutputText(response["output"]?.AsArray()
            ?? throw new AiProviderException("OpenAI", (int?)null));
    }

    public async Task<string> TranscribeAudioAsync(
        IFormFile file,
        CancellationToken cancellationToken)
    {
        if (file.Length is <= 0 or > 25 * 1024 * 1024)
        {
            throw new ArgumentException("Audio must be between 1 byte and 25 MB.");
        }

        var apiKey = GetApiKey();
        using var form = new MultipartFormDataContent();
        await using var stream = file.OpenReadStream();
        using var audioContent = new StreamContent(stream);
        if (!string.IsNullOrWhiteSpace(file.ContentType))
        {
            audioContent.Headers.ContentType = new MediaTypeHeaderValue(file.ContentType);
        }
        form.Add(audioContent, "file", Path.GetFileName(file.FileName));
        form.Add(new StringContent("gpt-transcribe"), "model");

        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            "https://api.openai.com/v1/audio/transcriptions");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        request.Content = form;

        using var response = await httpClient.SendAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken);
        var content = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new AiProviderException("OpenAI", (int)response.StatusCode);
        }

        return JsonNode.Parse(content)?["text"]?.GetValue<string>()
            ?? throw new AiProviderException("OpenAI", (int?)null);
    }

    private async Task<JsonObject> SendResponsesRequestAsync(
        JsonObject requestBody,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, ResponsesEndpoint);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", GetApiKey());
        request.Content = JsonContent.Create(requestBody);

        using var response = await httpClient.SendAsync(
            request,
            HttpCompletionOption.ResponseHeadersRead,
            cancellationToken);
        var content = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new AiProviderException("OpenAI", (int)response.StatusCode);
        }

        return JsonNode.Parse(content)?.AsObject()
            ?? throw new AiProviderException("OpenAI", (int?)null);
    }

    private string GetApiKey()
    {
        var apiKey = configuration["OpenAI:ApiKey"];
        return string.IsNullOrWhiteSpace(apiKey)
            ? throw new AiConfigurationException("Configure the OpenAI API key using OpenAI:ApiKey.")
            : apiKey;
    }

    private static string ReadOutputText(JsonArray output)
    {
        var text = output
            .Where(item => item?["type"]?.GetValue<string>() == "message")
            .SelectMany(item => item?["content"]?.AsArray() ?? [])
            .Where(item => item?["type"]?.GetValue<string>() == "output_text")
            .Select(item => item?["text"]?.GetValue<string>())
            .Where(value => !string.IsNullOrWhiteSpace(value));

        var result = string.Join(Environment.NewLine, text);
        return string.IsNullOrWhiteSpace(result)
            ? throw new AiProviderException("OpenAI", (int?)null)
            : result;
    }

    private static JsonArray CreateFunctionTools()
    {
        return new JsonArray
        {
            new JsonObject
            {
                ["type"] = "function",
                ["name"] = "search_demo_patients",
                ["description"] = "Search fictional, synthetic demo patients only.",
                ["parameters"] = new JsonObject
                {
                    ["type"] = "object",
                    ["properties"] = new JsonObject
                    {
                        ["name"] = new JsonObject { ["type"] = "string" }
                    },
                    ["required"] = new JsonArray("name"),
                    ["additionalProperties"] = false
                },
                ["strict"] = true
            },
            new JsonObject
            {
                ["type"] = "function",
                ["name"] = "list_demo_appointments",
                ["description"] = "List fictional demo appointments for a date. Use yyyy-MM-dd.",
                ["parameters"] = new JsonObject
                {
                    ["type"] = "object",
                    ["properties"] = new JsonObject
                    {
                        ["date"] = new JsonObject { ["type"] = "string" }
                    },
                    ["required"] = new JsonArray("date"),
                    ["additionalProperties"] = false
                },
                ["strict"] = true
            },
            new JsonObject
            {
                ["type"] = "function",
                ["name"] = "get_demo_medications",
                ["description"] = "Return fictional medication examples for a demo patient; not clinical advice.",
                ["parameters"] = new JsonObject
                {
                    ["type"] = "object",
                    ["properties"] = new JsonObject
                    {
                        ["patient_id"] = new JsonObject { ["type"] = "string" }
                    },
                    ["required"] = new JsonArray("patient_id"),
                    ["additionalProperties"] = false
                },
                ["strict"] = true
            }
        };
    }
}

/// <summary>A user or assistant chat message sent to the AI service.</summary>
public sealed record AiChatMessage(string Role, string Content);
