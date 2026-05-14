using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using ZenRead.Models;

namespace ZenRead.Services;

public interface IGeminiService
{
    Task<string> GenerateTextAsync(
        string systemPrompt,
        IEnumerable<GeminiTurn> turns,
        bool jsonMode = false,
        object? responseJsonSchema = null,
        int? maxOutputTokens = null,
        double? temperature = null,
        int? thinkingBudget = null,
        CancellationToken cancellationToken = default);
}

public record GeminiTurn(string Role, string Text);

internal sealed class GeminiGenerateContentRequest
{
    [JsonPropertyName("system_instruction")]
    public GeminiContent? SystemInstruction { get; set; }

    [JsonPropertyName("contents")]
    public List<GeminiContent> Contents { get; set; } = [];

    [JsonPropertyName("generationConfig")]
    public GeminiGenerationConfig? GenerationConfig { get; set; }
}

internal sealed class GeminiContent
{
    [JsonPropertyName("role")]
    public string? Role { get; set; }

    [JsonPropertyName("parts")]
    public List<GeminiPart> Parts { get; set; } = [];
}

internal sealed class GeminiPart
{
    [JsonPropertyName("text")]
    public string? Text { get; set; }
}

internal sealed class GeminiGenerationConfig
{
    [JsonPropertyName("responseMimeType")]
    public string? ResponseMimeType { get; set; }

    [JsonPropertyName("responseJsonSchema")]
    public object? ResponseJsonSchema { get; set; }

    [JsonPropertyName("maxOutputTokens")]
    public int? MaxOutputTokens { get; set; }

    [JsonPropertyName("temperature")]
    public double? Temperature { get; set; }

    [JsonPropertyName("thinkingConfig")]
    public GeminiThinkingConfig? ThinkingConfig { get; set; }
}

internal sealed class GeminiThinkingConfig
{
    [JsonPropertyName("thinkingBudget")]
    public int? ThinkingBudget { get; set; }
}

internal sealed class GeminiModelListResponse
{
    [JsonPropertyName("models")]
    public List<GeminiModelInfo> Models { get; set; } = [];
}

internal sealed class GeminiModelInfo
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("baseModelId")]
    public string? BaseModelId { get; set; }

    [JsonPropertyName("supportedGenerationMethods")]
    public List<string> SupportedGenerationMethods { get; set; } = [];
}

internal sealed class GeminiApiException : InvalidOperationException
{
    public HttpStatusCode StatusCode { get; }

    public GeminiApiException(HttpStatusCode statusCode, string message)
        : base(message)
    {
        StatusCode = statusCode;
    }
}

public class GeminiService : IGeminiService
{
    private static readonly string[] PreferredFallbackModels =
    [
        "gemini-2.5-flash",
        "gemini-2.5-flash-lite",
        "gemini-flash-latest",
        "gemini-2.0-flash",
        "gemini-2.0-flash-lite"
    ];

    private readonly HttpClient _httpClient;
    private readonly GeminiOptions _options;

    public GeminiService(HttpClient httpClient, IOptions<GeminiOptions> options)
    {
        _httpClient = httpClient;
        _options = options.Value;
    }

    public async Task<string> GenerateTextAsync(
        string systemPrompt,
        IEnumerable<GeminiTurn> turns,
        bool jsonMode = false,
        object? responseJsonSchema = null,
        int? maxOutputTokens = null,
        double? temperature = null,
        int? thinkingBudget = null,
        CancellationToken cancellationToken = default)
    {
        var apiKey = ResolveApiKey();
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new InvalidOperationException("Gemini API key chua duoc cau hinh.");
        }

        var request = new GeminiGenerateContentRequest
        {
            SystemInstruction = new GeminiContent
            {
                Parts = new List<GeminiPart>
                {
                    new() { Text = systemPrompt }
                }
            },
            Contents = turns.Select(turn => new GeminiContent
            {
                Role = NormalizeRole(turn.Role),
                Parts = new List<GeminiPart>
                {
                    new() { Text = turn.Text }
                }
            }).ToList(),
            GenerationConfig = jsonMode || maxOutputTokens.HasValue || temperature.HasValue || thinkingBudget.HasValue
                ? new GeminiGenerationConfig
                {
                    ResponseMimeType = jsonMode ? "application/json" : null,
                    ResponseJsonSchema = jsonMode ? responseJsonSchema : null,
                    MaxOutputTokens = maxOutputTokens,
                    Temperature = temperature,
                    ThinkingConfig = thinkingBudget.HasValue
                        ? new GeminiThinkingConfig
                        {
                            ThinkingBudget = thinkingBudget
                        }
                        : null
                }
                : null
        };

        var requestJson = JsonSerializer.Serialize(request, new JsonSerializerOptions
        {
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        });

        var configuredModel = NormalizeModelId(_options.Model);

        try
        {
            return await SendGenerateRequestAsync(configuredModel, apiKey, requestJson, cancellationToken);
        }
        catch (GeminiApiException ex) when (ShouldRetryWithFallback(ex))
        {
            var fallbackModel = await DiscoverFallbackModelAsync(apiKey, configuredModel, cancellationToken);
            if (string.IsNullOrWhiteSpace(fallbackModel) ||
                string.Equals(fallbackModel, configuredModel, StringComparison.OrdinalIgnoreCase))
            {
                throw;
            }

            Console.WriteLine($"Gemini model '{configuredModel}' is unavailable. Falling back to '{fallbackModel}'.");
            return await SendGenerateRequestAsync(fallbackModel, apiKey, requestJson, cancellationToken);
        }
    }

    private async Task<string> SendGenerateRequestAsync(
        string modelId,
        string apiKey,
        string requestJson,
        CancellationToken cancellationToken)
    {
        using var httpRequest = new HttpRequestMessage(
            HttpMethod.Post,
            $"/v1beta/models/{modelId}:generateContent")
        {
            Content = new StringContent(requestJson, Encoding.UTF8, "application/json")
        };
        httpRequest.Headers.Add("x-goog-api-key", apiKey);

        using var response = await _httpClient.SendAsync(httpRequest, cancellationToken);
        var responseText = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            throw new GeminiApiException(response.StatusCode, ParseGeminiError(responseText));
        }

        using var doc = JsonDocument.Parse(responseText);
        var text = ExtractCandidateText(doc.RootElement);
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new InvalidOperationException("Gemini khong tra ve noi dung hop le.");
        }

        return text;
    }

    private async Task<string?> DiscoverFallbackModelAsync(
        string apiKey,
        string currentModel,
        CancellationToken cancellationToken)
    {
        using var httpRequest = new HttpRequestMessage(HttpMethod.Get, "/v1beta/models?pageSize=1000");
        httpRequest.Headers.Add("x-goog-api-key", apiKey);

        using var response = await _httpClient.SendAsync(httpRequest, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return null;
        }

        var responseText = await response.Content.ReadAsStringAsync(cancellationToken);
        var payload = JsonSerializer.Deserialize<GeminiModelListResponse>(responseText);
        var supportedModels = (payload?.Models ?? [])
            .Where(SupportsGenerateContent)
            .Select(GetRequestModelId)
            .Where(model => !string.IsNullOrWhiteSpace(model))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (supportedModels.Count == 0)
        {
            return null;
        }

        foreach (var candidate in PreferredFallbackModels)
        {
            var match = supportedModels.FirstOrDefault(model =>
                string.Equals(model, candidate, StringComparison.OrdinalIgnoreCase));
            if (!string.IsNullOrWhiteSpace(match))
            {
                return match;
            }
        }

        return supportedModels
            .Where(model => !string.Equals(model, currentModel, StringComparison.OrdinalIgnoreCase))
            .OrderBy(model => ContainsPreviewQualifier(model) ? 1 : 0)
            .ThenBy(model => model.Contains("lite", StringComparison.OrdinalIgnoreCase) ? 1 : 0)
            .FirstOrDefault(IsUsableFlashModel)
            ?? supportedModels.FirstOrDefault(model =>
                !string.Equals(model, currentModel, StringComparison.OrdinalIgnoreCase) &&
                model.StartsWith("gemini-", StringComparison.OrdinalIgnoreCase));
    }

    private string ResolveApiKey()
    {
        return !string.IsNullOrWhiteSpace(_options.ApiKey)
            ? _options.ApiKey
            : (Environment.GetEnvironmentVariable("GEMINI_API_KEY")
                ?? Environment.GetEnvironmentVariable("GOOGLE_API_KEY")
                ?? string.Empty);
    }

    private static string NormalizeRole(string role)
    {
        return role.Trim().ToLowerInvariant() switch
        {
            "assistant" => "model",
            "model" => "model",
            _ => "user"
        };
    }

    private static string ExtractCandidateText(JsonElement root)
    {
        if (!root.TryGetProperty("candidates", out var candidates) || candidates.GetArrayLength() == 0)
        {
            return string.Empty;
        }

        foreach (var candidate in candidates.EnumerateArray())
        {
            if (!candidate.TryGetProperty("content", out var content) ||
                !content.TryGetProperty("parts", out var parts) ||
                parts.GetArrayLength() == 0)
            {
                continue;
            }

            var builder = new StringBuilder();
            foreach (var part in parts.EnumerateArray())
            {
                if (!part.TryGetProperty("text", out var textElement))
                {
                    continue;
                }

                var text = textElement.GetString();
                if (!string.IsNullOrWhiteSpace(text))
                {
                    builder.Append(text);
                }
            }

            if (builder.Length > 0)
            {
                return builder.ToString();
            }
        }

        return string.Empty;
    }

    private static bool SupportsGenerateContent(GeminiModelInfo model)
    {
        return model.SupportedGenerationMethods.Any(method =>
            string.Equals(method, "generateContent", StringComparison.OrdinalIgnoreCase));
    }

    private static string GetRequestModelId(GeminiModelInfo model)
    {
        return NormalizeModelId(
            !string.IsNullOrWhiteSpace(model.BaseModelId)
                ? model.BaseModelId
                : model.Name);
    }

    private static string NormalizeModelId(string? modelId)
    {
        var value = (modelId ?? string.Empty).Trim();
        return value.StartsWith("models/", StringComparison.OrdinalIgnoreCase)
            ? value["models/".Length..]
            : value;
    }

    private static bool ShouldRetryWithFallback(GeminiApiException ex)
    {
        return ex.StatusCode == HttpStatusCode.NotFound ||
            ex.Message.Contains("not found for API version", StringComparison.OrdinalIgnoreCase) ||
            ex.Message.Contains("is not supported for generateContent", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsUsableFlashModel(string model)
    {
        return model.Contains("flash", StringComparison.OrdinalIgnoreCase) &&
            !model.Contains("image", StringComparison.OrdinalIgnoreCase) &&
            !model.Contains("tts", StringComparison.OrdinalIgnoreCase) &&
            !model.Contains("live", StringComparison.OrdinalIgnoreCase) &&
            !model.Contains("embedding", StringComparison.OrdinalIgnoreCase) &&
            !model.Contains("aqa", StringComparison.OrdinalIgnoreCase);
    }

    private static bool ContainsPreviewQualifier(string model)
    {
        return model.Contains("preview", StringComparison.OrdinalIgnoreCase) ||
            model.Contains("exp", StringComparison.OrdinalIgnoreCase);
    }

    private static string ParseGeminiError(string responseText)
    {
        try
        {
            using var doc = JsonDocument.Parse(responseText);
            var root = doc.RootElement;
            if (root.TryGetProperty("error", out var error))
            {
                var message = error.TryGetProperty("message", out var msg) ? msg.GetString() : null;
                return string.IsNullOrWhiteSpace(message) ? "Gemini API tra ve loi." : message!;
            }
        }
        catch
        {
        }

        return string.IsNullOrWhiteSpace(responseText) ? "Gemini API tra ve loi." : responseText;
    }
}
