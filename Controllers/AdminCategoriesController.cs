using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ZenRead.Data;
using ZenRead.Entities;
using ZenRead.Models;
using ZenRead.Services;

namespace ZenRead.Controllers;

[Route("Admin/Categories")]
public class AdminCategoriesController : Controller
{
    private readonly AppDbContext _context;
    private readonly IAdminBookService _adminBookService;

    public AdminCategoriesController(AppDbContext context, IAdminBookService adminBookService)
    {
        _context = context;
        _adminBookService = adminBookService;
    }

    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        if (!await IsAdminAsync(cancellationToken))
        {
            return RedirectToAction("Index", "Home");
        }

        var categories = await _context.Categories
            .AsNoTracking()
            .GroupJoin(
                _context.Books.AsNoTracking(),
                category => category.CategoryName,
                book => book.Category,
                (category, books) => new CategoryRowViewModel
                {
                    Id = category.Id,
                    CategoryName = category.CategoryName,
                    Description = category.Description,
                    BookCount = books.Count(),
                    CreatedAt = category.CreatedAt
                })
            .OrderBy(category => category.CategoryName)
            .ToListAsync(cancellationToken);

        ViewData["IsAdmin"] = true;
        return View(new CategoryIndexViewModel
        {
            Categories = categories
        });
    }

    [HttpGet("Create")]
    public async Task<IActionResult> Create(CancellationToken cancellationToken)
    {
        if (!await IsAdminAsync(cancellationToken))
        {
            return RedirectToAction("Index", "Home");
        }

        ViewData["IsAdmin"] = true;
        return View(new CreateCategoryViewModel());
    }

    [HttpPost("Create")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreateCategoryViewModel model, CancellationToken cancellationToken)
    {
        if (!await IsAdminAsync(cancellationToken))
        {
            return RedirectToAction("Index", "Home");
        }

        if (!ModelState.IsValid)
        {
            ViewData["IsAdmin"] = true;
            return View(model);
        }

        var normalizedCategoryName = model.CategoryName.Trim();
        var description = string.IsNullOrWhiteSpace(model.Description) ? null : model.Description.Trim();

        var categoryExists = await _context.Categories.AnyAsync(
            category => category.CategoryName == normalizedCategoryName,
            cancellationToken);

        if (categoryExists)
        {
            ModelState.AddModelError(nameof(model.CategoryName), "Category này đã tồn tại.");
            ViewData["IsAdmin"] = true;
            return View(model);
        }

        var categoryEntity = new Category
        {
            CategoryName = normalizedCategoryName,
            Description = description,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        _context.Categories.Add(categoryEntity);
        await _context.SaveChangesAsync(cancellationToken);

        TempData["AdminSuccessMessage"] = $"Tạo category \"{categoryEntity.CategoryName}\" thành công.";
        return RedirectToAction(nameof(Index));
    }

    private async Task<bool> IsAdminAsync(CancellationToken cancellationToken)
    {
        if (!Request.Cookies.TryGetValue("zen_user_id", out var userIdValue) || !int.TryParse(userIdValue, out var userId))
        {
            return false;
        }

        return await _adminBookService.IsAdminUserAsync(userId, cancellationToken);
    }
}
