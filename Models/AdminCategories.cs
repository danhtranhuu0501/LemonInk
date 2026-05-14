using System.ComponentModel.DataAnnotations;

namespace ZenRead.Models;

public class CategoryIndexViewModel
{
    public List<CategoryRowViewModel> Categories { get; set; } = [];
}

public class CategoryRowViewModel
{
    public int Id { get; set; }
    public string CategoryName { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int BookCount { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class CreateCategoryViewModel
{
    [Required(ErrorMessage = "Vui lòng nhập tên category.")]
    [StringLength(100, ErrorMessage = "Tên category không được vượt quá 100 ký tự.")]
    [Display(Name = "Tên category")]
    public string CategoryName { get; set; } = string.Empty;

    [StringLength(1000, ErrorMessage = "Mô tả không được vượt quá 1000 ký tự.")]
    [Display(Name = "Mô tả")]
    public string Description { get; set; } = string.Empty;
}
