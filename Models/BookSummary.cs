using ZenRead.DTOs;

namespace ZenRead.Models;

public class BookSummary
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Author { get; set; } = string.Empty;
    public string CoverUrl { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public decimal Rating { get; set; }
    public int ReadingTimeMinutes { get; set; }
    public string Introduction { get; set; } = string.Empty;
    public bool HasPdf { get; set; }
    public string PdfUrl { get; set; } = string.Empty;
    public string? PdfFileName { get; set; }
    public long MediaVersion { get; set; }
    public bool HasTableOfContents { get; set; }
    public string TableOfContentsTitle { get; set; } = "Mục lục";
    public string TableOfContentsContent { get; set; } = string.Empty;
    public AiSummaryResponse? CachedAiSummary { get; set; }
    public List<Chapter> Chapters { get; set; } = new();
}

public class Chapter
{
    public int Number { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public int ReadingTimeMinutes { get; set; }
}

public class ChatMessage
{
    public string Content { get; set; } = string.Empty;
    public bool IsUser { get; set; }
    public DateTime Timestamp { get; set; } = DateTime.Now;
}
