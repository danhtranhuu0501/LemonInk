using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ZenRead.Entities;

public class Book
{
    [Key]
    public int Id { get; set; }

    [Required]
    [MaxLength(500)]
    public string Title { get; set; } = string.Empty;

    [Required]
    [MaxLength(300)]
    public string Author { get; set; } = string.Empty;

    [Required]
    [MaxLength(100)]
    public string Category { get; set; } = string.Empty;

    [Range(0, 10)]
    public decimal Rating { get; set; }

    public int ReadingTimeMinutes { get; set; }

    [MaxLength(500)]
    public string? CoverUrl { get; set; }

    [MaxLength(2000)]
    public string? CoverGradient { get; set; }

    [MaxLength(5000)]
    public string? CoverSvg { get; set; }

    [MaxLength(3000)]
    public string? Introduction { get; set; }

    [MaxLength(255)]
    public string? CoverImageFileName { get; set; }

    [MaxLength(150)]
    public string? CoverImageContentType { get; set; }

    [Column(TypeName = "varbinary(max)")]
    public byte[]? CoverImageData { get; set; }

    [MaxLength(255)]
    public string? PdfFileName { get; set; }

    [MaxLength(150)]
    public string? PdfContentType { get; set; }

    [Column(TypeName = "varbinary(max)")]
    public byte[]? PdfData { get; set; }

    [Column(TypeName = "nvarchar(max)")]
    public string? ExtractedText { get; set; }

    [MaxLength(520)]
    public string? AiShortSummary { get; set; }

    [Column(TypeName = "nvarchar(max)")]
    public string? AiFullSummary { get; set; }

    [Column(TypeName = "nvarchar(max)")]
    public string? AiMainCharactersJson { get; set; }

    [MaxLength(80)]
    public string? AiSummaryGenre { get; set; }

    [Column(TypeName = "nvarchar(max)")]
    public string? AiHighlightsJson { get; set; }

    [MaxLength(64)]
    public string? AiSummaryContextHash { get; set; }

    public DateTime? AiSummaryGeneratedAt { get; set; }

    public bool IsFeatured { get; set; }

    public bool IsPublished { get; set; } = true;

    public int Views { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAt { get; set; }

    // Navigation properties
    public ICollection<Chapter> Chapters { get; set; } = new List<Chapter>();
    public ICollection<Bookmark> Bookmarks { get; set; } = new List<Bookmark>();
    public ICollection<Note> Notes { get; set; } = new List<Note>();
}
