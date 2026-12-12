using System.Text.Json.Nodes;
using System.Net.Http.Json;

namespace HospitalManagement.API.AI;

public sealed class GoogleVideoService(
    IHttpClientFactory httpClientFactory,
    IConfiguration configuration,
    IWebHostEnvironment environment) : IGoogleVideoService
{
    public async Task<Guid> GenerateAsync(
        long ownerUserId,
        string prompt,
        CancellationToken cancellationToken)
    {
        var apiKey = configuration["Google:ApiKey"];
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new AiConfigurationException("Configure the Google API key using Google:ApiKey.");
        }

        var model = configuration["Google:VideoModel"] ?? "gemini-omni-1.2-flash";
        var requestUri = $"https://generativelanguage.googleapis.com/v1beta/interactions?key={Uri.EscapeDataString(apiKey)}";
        var requestBody = new JsonObject
        {
            ["model"] = model,
            ["input"] = prompt,
            ["response_format"] = new JsonObject
            {
                ["type"] = "video",
                ["aspect_ratio"] = "16:9"
            }
        };

        using var response = await httpClientFactory.CreateClient("google-video").PostAsJsonAsync(
            requestUri,
            requestBody,
            cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new AiProviderException("Google video generation", (int)response.StatusCode);
        }

        var root = JsonNode.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        var videoData = root?["steps"]?.AsArray()
            .Where(step => step?["type"]?.GetValue<string>() == "model_output")
            .SelectMany(step => step?["content"]?.AsArray() ?? [])
            .FirstOrDefault(content => content?["type"]?.GetValue<string>() == "video")?["data"]?
            .GetValue<string>();
        if (string.IsNullOrWhiteSpace(videoData))
        {
            throw new AiProviderException("Google video generation", (int?)null);
        }

        byte[] videoBytes;
        try
        {
            videoBytes = Convert.FromBase64String(videoData);
        }
        catch (FormatException exception)
        {
            throw new AiProviderException("Google video generation", (int?)null, exception);
        }

        if (videoBytes.Length == 0 || videoBytes.Length > 100 * 1024 * 1024)
        {
            throw new AiProviderException("Google video generation", (int?)null);
        }

        var videoId = Guid.NewGuid();
        var directory = Path.Combine(
            environment.ContentRootPath,
            "App_Data",
            "generated-videos",
            ownerUserId.ToString());
        Directory.CreateDirectory(directory);
        await File.WriteAllBytesAsync(
            Path.Combine(directory, $"{videoId:N}.mp4"),
            videoBytes,
            cancellationToken);
        return videoId;
    }

    public string? GetVideoPath(long ownerUserId, Guid videoId)
    {
        var path = Path.Combine(
            environment.ContentRootPath,
            "App_Data",
            "generated-videos",
            ownerUserId.ToString(),
            $"{videoId:N}.mp4");
        return System.IO.File.Exists(path) ? path : null;
    }
}
