using System.Text;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using System.IO.Compression;
using System.Xml;
using System.Xml.Linq;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.TextExtractor;

namespace HospitalManagement.API.AI;

public sealed class QdrantDocumentService(
    IHttpClientFactory httpClientFactory,
    IOpenAiAiService openAiAiService,
    IConfiguration configuration) : IQdrantDocumentService
{
    private const int ChunkSize = 1200;
    private const int ChunkOverlap = 180;
    private const int MaximumDocumentSize = 10 * 1024 * 1024;
    private readonly string _collection = configuration["Ai:QdrantCollection"] ?? "hospital_demo_documents";
    private readonly string _baseUrl = (configuration["Ai:QdrantUrl"] ?? "http://localhost:6333").TrimEnd('/');

    public async Task<AiDocumentResponse> AddAsync(
        long ownerUserId,
        IFormFile file,
        CancellationToken cancellationToken)
    {
        if (file.Length is <= 0 or > MaximumDocumentSize)
        {
            throw new ArgumentException("Documents must be between 1 byte and 10 MB.");
        }

        var documentName = Path.GetFileName(file.FileName);
        var text = await ExtractTextAsync(file, cancellationToken);
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new ArgumentException("No text could be extracted from the uploaded document.");
        }

        if (text.Length > 1_000_000)
        {
            throw new ArgumentException("Extracted document text cannot exceed 1,000,000 characters.");
        }

        var chunks = SplitIntoChunks(text);
        var embeddings = await openAiAiService.CreateEmbeddingsAsync(chunks, cancellationToken);
        if (embeddings.Count != chunks.Count)
        {
            throw new AiProviderException("OpenAI", (int?)null);
        }

        await EnsureCollectionAsync(embeddings[0].Length, cancellationToken);

        var documentId = Guid.NewGuid();
        var points = new JsonArray();
        for (var index = 0; index < chunks.Count; index++)
        {
            points.Add(new JsonObject
            {
                ["id"] = Guid.NewGuid().ToString(),
                ["vector"] = System.Text.Json.JsonSerializer.SerializeToNode(embeddings[index]),
                ["payload"] = new JsonObject
                {
                    ["document_id"] = documentId.ToString(),
                    ["document_name"] = documentName,
                    ["owner_user_id"] = ownerUserId,
                    ["text"] = chunks[index]
                }
            });
        }

        var qdrant = CreateQdrantClient();
        using var response = await qdrant.PutAsJsonAsync(
            CollectionUri("points?wait=true"),
            new JsonObject { ["points"] = points },
            cancellationToken);
        EnsureSuccess(response);

        return new AiDocumentResponse(documentId, documentName, chunks.Count);
    }

    public async Task<IReadOnlyList<AiDocumentSummary>> ListAsync(
        long ownerUserId,
        CancellationToken cancellationToken)
    {
        await EnsureCollectionAsync(1536, cancellationToken);
        var qdrant = CreateQdrantClient();
        using var response = await qdrant.PostAsJsonAsync(
            CollectionUri("points/scroll"),
            new JsonObject
            {
                ["limit"] = 1000,
                ["with_payload"] = new JsonArray("document_id", "document_name", "owner_user_id"),
                ["with_vectors"] = false,
                ["filter"] = OwnerFilter(ownerUserId)
            },
            cancellationToken);
        EnsureSuccess(response);
        var root = JsonNode.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        var points = root?["result"]?["points"]?.AsArray() ?? [];
        return points
            .Select(point => point?["payload"])
            .Where(payload => payload?["document_id"] is not null)
            .GroupBy(payload => payload!["document_id"]!.GetValue<string>())
            .Select(group => new AiDocumentSummary(
                Guid.Parse(group.Key),
                group.First()?["document_name"]?.GetValue<string>() ?? "Untitled document"))
            .ToArray();
    }

    public async Task<string> AskAsync(
        long ownerUserId,
        string question,
        CancellationToken cancellationToken)
    {
        var embeddings = await openAiAiService.CreateEmbeddingsAsync([question], cancellationToken);
        await EnsureCollectionAsync(embeddings[0].Length, cancellationToken);

        var qdrant = CreateQdrantClient();
        using var response = await qdrant.PostAsJsonAsync(
            CollectionUri("points/query"),
            new JsonObject
            {
                ["query"] = System.Text.Json.JsonSerializer.SerializeToNode(embeddings[0]),
                ["limit"] = 5,
                ["with_payload"] = true,
                ["filter"] = OwnerFilter(ownerUserId)
            },
            cancellationToken);
        EnsureSuccess(response);
        var root = JsonNode.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
        var points = root?["result"]?["points"]?.AsArray() ?? [];
        var excerpts = points
            .Select(point =>
            {
                var payload = point?["payload"];
                var name = payload?["document_name"]?.GetValue<string>() ?? "Untitled document";
                var text = payload?["text"]?.GetValue<string>();
                return string.IsNullOrWhiteSpace(text) ? null : $"Document: {name}\n{text}";
            })
            .Where(excerpt => excerpt is not null)
            .Cast<string>()
            .ToArray();

        if (excerpts.Length == 0)
        {
            return "I couldn't find supporting text in your uploaded demo documents.";
        }

        return await openAiAiService.AnswerFromDocumentsAsync(question, excerpts, cancellationToken);
    }

    public async Task DeleteAsync(
        long ownerUserId,
        Guid documentId,
        CancellationToken cancellationToken)
    {
        await EnsureCollectionAsync(1536, cancellationToken);
        var qdrant = CreateQdrantClient();
        using var response = await qdrant.PostAsJsonAsync(
            CollectionUri("points/delete?wait=true"),
            new JsonObject
            {
                ["filter"] = new JsonObject
                {
                    ["must"] = new JsonArray
                    {
                        new JsonObject
                        {
                            ["key"] = "document_id",
                            ["match"] = new JsonObject { ["value"] = documentId.ToString() }
                        },
                        OwnerCondition(ownerUserId)
                    }
                }
            },
            cancellationToken);
        EnsureSuccess(response);
    }

    private async Task EnsureCollectionAsync(int vectorSize, CancellationToken cancellationToken)
    {
        var qdrant = CreateQdrantClient();
        using var response = await qdrant.GetAsync(CollectionUri(string.Empty), cancellationToken);
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        if (response.StatusCode != System.Net.HttpStatusCode.NotFound)
        {
            EnsureSuccess(response);
        }

        using var createResponse = await qdrant.PutAsJsonAsync(
            CollectionUri(string.Empty),
            new JsonObject
            {
                ["vectors"] = new JsonObject
                {
                    ["size"] = vectorSize,
                    ["distance"] = "Cosine"
                }
            },
            cancellationToken);
        EnsureSuccess(createResponse);
    }

    private HttpClient CreateQdrantClient()
    {
        var client = httpClientFactory.CreateClient("qdrant");
        client.BaseAddress = new Uri(_baseUrl + "/", UriKind.Absolute);
        var apiKey = configuration["Ai:QdrantApiKey"];
        if (!string.IsNullOrWhiteSpace(apiKey))
        {
            client.DefaultRequestHeaders.Remove("api-key");
            client.DefaultRequestHeaders.Add("api-key", apiKey);
        }

        return client;
    }

    private string CollectionUri(string suffix)
    {
        var collectionPath = $"collections/{Uri.EscapeDataString(_collection)}";
        return string.IsNullOrEmpty(suffix) ? collectionPath : $"{collectionPath}/{suffix}";
    }

    private static JsonObject OwnerFilter(long ownerUserId)
        => new()
        {
            ["must"] = new JsonArray { OwnerCondition(ownerUserId) }
        };

    private static JsonObject OwnerCondition(long ownerUserId)
        => new()
        {
            ["key"] = "owner_user_id",
            ["match"] = new JsonObject { ["value"] = ownerUserId }
        };

    private static void EnsureSuccess(HttpResponseMessage response)
    {
        if (!response.IsSuccessStatusCode)
        {
            throw new AiProviderException("Qdrant", (int)response.StatusCode);
        }
    }

    private async Task<string> ExtractTextAsync(
        IFormFile file,
        CancellationToken cancellationToken)
    {
        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (extension is not (".txt" or ".md" or ".xml" or ".json" or ".csv" or ".pdf"
            or ".docx" or ".xlsx" or ".png" or ".jpg" or ".jpeg" or ".webp"))
        {
            throw new ArgumentException("Supported formats are PDF, DOCX, XLSX, TXT, Markdown, XML, JSON, CSV, PNG, JPG, and WebP.");
        }

        await using var stream = file.OpenReadStream();
        if (extension == ".pdf")
        {
            using var document = PdfDocument.Open(stream);
            var text = string.Join(
                Environment.NewLine,
                document.GetPages().Select(page => ContentOrderTextExtractor.GetText(page)));
            return text;
        }

        if (extension is ".png" or ".jpg" or ".jpeg" or ".webp")
        {
            using var memory = new MemoryStream();
            await stream.CopyToAsync(memory, cancellationToken);
            var mediaType = extension switch
            {
                ".png" => "image/png",
                ".webp" => "image/webp",
                _ => "image/jpeg"
            };
            return await openAiAiService.ExtractTextFromImageAsync(
                memory.ToArray(),
                mediaType,
                cancellationToken);
        }

        if (extension is ".docx" or ".xlsx")
        {
            using var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);
            if (archive.Entries.Any(entry => entry.Length > MaximumDocumentSize)
                || archive.Entries.Sum(entry => entry.Length) > 20L * MaximumDocumentSize)
            {
                throw new ArgumentException("Expanded office documents cannot exceed 20 MB.");
            }

            return extension == ".docx"
                ? ExtractDocxText(archive)
                : ExtractXlsxText(archive);
        }

        if (extension == ".xml")
        {
            var document = LoadXml(stream);
            return string.Join(" ", document.DescendantNodes().OfType<XText>().Select(node => node.Value));
        }

        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        return await reader.ReadToEndAsync(cancellationToken);
    }

    private static string ExtractDocxText(ZipArchive archive)
    {
        var entry = archive.GetEntry("word/document.xml")
            ?? throw new ArgumentException("The DOCX file is missing its document content.");
        using var stream = entry.Open();
        var document = LoadXml(stream);
        return string.Join(
            Environment.NewLine,
            document.Descendants().Where(element => element.Name.LocalName == "p")
                .Select(paragraph => string.Concat(
                    paragraph.Descendants().Where(element => element.Name.LocalName == "t")
                        .Select(element => element.Value))));
    }

    private static string ExtractXlsxText(ZipArchive archive)
    {
        var sharedStrings = new List<string>();
        var sharedStringsEntry = archive.GetEntry("xl/sharedStrings.xml");
        if (sharedStringsEntry is not null)
        {
            using var sharedStream = sharedStringsEntry.Open();
            sharedStrings = LoadXml(sharedStream).Descendants()
                .Where(element => element.Name.LocalName == "si")
                .Select(item => string.Concat(
                    item.Descendants().Where(element => element.Name.LocalName == "t")
                        .Select(element => element.Value)))
                .ToList();
        }

        var worksheets = archive.Entries
            .Where(entry => entry.FullName.StartsWith("xl/worksheets/sheet", StringComparison.Ordinal)
                && entry.FullName.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
            .OrderBy(entry => entry.FullName, StringComparer.Ordinal)
            .ToArray();
        var rows = new List<string>();
        foreach (var worksheet in worksheets)
        {
            using var worksheetStream = worksheet.Open();
            var document = LoadXml(worksheetStream);
            rows.AddRange(document.Descendants()
                .Where(element => element.Name.LocalName == "row")
                .Select(row => string.Join("\t", row.Elements()
                    .Where(element => element.Name.LocalName == "c")
                    .Select(cell => ReadSpreadsheetCell(cell, sharedStrings)))));
        }

        return string.Join(Environment.NewLine, rows);
    }

    private static string ReadSpreadsheetCell(XElement cell, IReadOnlyList<string> sharedStrings)
    {
        if (cell.Attribute("t")?.Value == "inlineStr")
        {
            return string.Concat(cell.Descendants()
                .Where(element => element.Name.LocalName == "t")
                .Select(element => element.Value));
        }

        var value = cell.Elements().FirstOrDefault(element => element.Name.LocalName == "v")?.Value ?? string.Empty;
        if (cell.Attribute("t")?.Value == "s"
            && int.TryParse(value, out var sharedStringIndex)
            && sharedStringIndex >= 0
            && sharedStringIndex < sharedStrings.Count)
        {
            return sharedStrings[sharedStringIndex];
        }

        return value;
    }

    private static XDocument LoadXml(Stream stream)
    {
        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null
        };
        using var reader = XmlReader.Create(stream, settings);
        return XDocument.Load(reader);
    }

    private static List<string> SplitIntoChunks(string text)
    {
        var chunks = new List<string>();
        var start = 0;
        while (start < text.Length)
        {
            var length = Math.Min(ChunkSize, text.Length - start);
            var chunk = text.Substring(start, length).Trim();
            if (chunk.Length > 0)
            {
                chunks.Add(chunk);
            }

            if (start + length >= text.Length)
            {
                break;
            }

            start += ChunkSize - ChunkOverlap;
        }

        return chunks;
    }
}

/// <summary>Metadata for a newly indexed synthetic demo document.</summary>
public sealed record AiDocumentResponse(Guid DocumentId, string FileName, int ChunkCount);

/// <summary>Metadata for a document owned by the authenticated user.</summary>
public sealed record AiDocumentSummary(Guid DocumentId, string FileName);
