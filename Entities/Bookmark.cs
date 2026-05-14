using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ZenRead.Entities;

public class Bookmark
{
    [Key]
    public int Id { get; set; }

    [Required]
    public int UserId { get; set; }

    [Required]
    public int BookId { get; set; }

    public int ProgressPercent { get; set; }

    [MaxLength(50)]
    public string Status { get; set; } = "Unread"; // Unread, Reading, Completed

    public int? LastChapterNumber { get; set; }

    public DateTime? LastReadAt { get; set; }

    public DateTime SavedAt { get; set; } = DateTime.UtcNow;

    // Navigation properties
    [ForeignKey("UserId")]
    public User? User { get; set; }

    [ForeignKey("BookId")]
    public Book? Book { get; set; }
}
