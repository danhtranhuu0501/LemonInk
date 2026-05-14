using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace ZenRead.Models;

public class CreateBookViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập tên truyện.")]
    [StringLength(500, ErrorMessage = "Tên truyện không được vượt quá 500 ký tự.")]
    [Display(Name = "Tên truyện")]
    public string Title { get; set; } = string.Empty;

    [StringLength(3000, ErrorMessage = "Mô tả không được vượt quá 3000 ký tự.")]
    [Display(Name = "Mô tả")]
    public string Description { get; set; } = string.Empty;

    [Display(Name = "File PDF")]
    public IFormFile? PdfFile { get; set; }

    [Display(Name = "Ảnh bìa")]
    public IFormFile? CoverImage { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập thể loại.")]
    [StringLength(100, ErrorMessage = "Thể loại không được vượt quá 100 ký tự.")]
    [Display(Name = "Thể loại")]
    public string Category { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập tác giả.")]
    [StringLength(300, ErrorMessage = "Tên tác giả không được vượt quá 300 ký tự.")]
    [Display(Name = "Tác giả")]
    public string Author { get; set; } = string.Empty;

    [Display(Name = "Dấu mốc chương")]
    public string? ChapterMarkers { get; set; }

    public List<string> AvailableCategories { get; set; } = new();

    public string? ExistingPdfFileName { get; set; }
    public string? ExistingCoverFileName { get; set; }
}
