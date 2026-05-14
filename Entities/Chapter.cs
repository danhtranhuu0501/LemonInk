using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ZenRead.Entities;

public class Chapter
{
    [Key]
    public int Id { get; set; }

    [Required]
    public int BookId { get; set; }

    public int Number { get; set; }

    [Required]
    [MaxLength(500)]
    public string Title { get; set; } = string.Empty;

    public string? Content { get; set; }

    public int ReadingTimeMinutes { get; set; }

    // Navigation property
    [ForeignKey("BookId")]
    public Book? Book { get; set; }
}
