using System.Text.Json.Serialization;

namespace ZenRead.DTOs;

public class AiSummaryRequest
{
    [JsonPropertyName("bookId")]
    public int BookId { get; set; }
}

public class AiChatMessageDto
{
    [JsonPropertyName("role")]
    public string Role { get; set; } = string.Empty;

    [JsonPropertyName("content")]
    public string Content { get; set; } = string.Empty;
}

public class AiChatRequest
{
    [JsonPropertyName("bookId")]
    public int BookId { get; set; }

    [JsonPropertyName("question")]
    public string Question { get; set; } = string.Empty;

    [JsonPropertyName("history")]
    public List<AiChatMessageDto>? History { get; set; }
}

public record AiSummaryResponse(
    string ShortSummary,
    string FullSummary,
    List<string> MainCharacters,
    string Genre,
    List<string> Highlights
);

public record AiChatResponse(
    string Answer
);
