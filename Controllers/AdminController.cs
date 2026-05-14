using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ZenRead.Data;
using ZenRead.Models;
using ZenRead.Services;

namespace ZenRead.Controllers;

public class AdminController : Controller
{
    private readonly AppDbContext _context;
    private readonly IAdminBookService _adminBookService;

    public AdminController(AppDbContext context, IAdminBookService adminBookService)
    {
        _context = context;
        _adminBookService = adminBookService;
    }

    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        if (!await IsAdminAsync(cancellationToken))
        {
            return RedirectToAction("Index", "Home");
        }

        var totalBooks = await _context.Books.CountAsync(cancellationToken);
        var totalUsers = await _context.Users.CountAsync(cancellationToken);
        var avgRating = totalBooks > 0 ? await _context.Books.AverageAsync(b => b.Rating, cancellationToken) : 0;
        var monthlyReads = await _context.Bookmarks.CountAsync(
            bm => bm.LastReadAt >= DateTime.UtcNow.AddDays(-30) || bm.SavedAt >= DateTime.UtcNow.AddDays(-30),
            cancellationToken);
        var completedReads = await _context.Bookmarks.CountAsync(bm => bm.Status == "Completed", cancellationToken);
        var completionRate = totalUsers > 0 ? (decimal)completedReads / totalUsers * 100 : 0;

        var lastMonthUsers = await _context.Users.CountAsync(
            u => u.CreatedAt >= DateTime.UtcNow.AddDays(-60) && u.CreatedAt < DateTime.UtcNow.AddDays(-30),
            cancellationToken);
        var thisMonthUsers = await _context.Users.CountAsync(
            u => u.CreatedAt >= DateTime.UtcNow.AddDays(-30),
            cancellationToken);
        var growthPercent = lastMonthUsers > 0 ? (decimal)(thisMonthUsers - lastMonthUsers) / lastMonthUsers * 100 : 0;

        var stats = new DashboardStats
        {
            TotalBooks = totalBooks,
            TotalUsers = totalUsers,
            AvgRating = Math.Round(avgRating, 2),
            MonthlyReads = monthlyReads,
            GrowthPercent = Math.Round(growthPercent, 2),
            CompletionRate = Math.Round(completionRate, 2)
        };

        var books = await _context.Books
            .OrderByDescending(b => b.UpdatedAt ?? b.CreatedAt)
            .Take(20)
            .Select(b => new BookRow
            {
                Id = b.Id,
                Title = b.Title,
                Author = b.Author,
                Rating = b.Rating,
                Status = b.IsPublished ? "Published" : "Draft",
                DateAdded = b.CreatedAt,
                Views = b.Views
            })
            .ToListAsync(cancellationToken);

        var notifications = new List<Notification>
        {
            new()
            {
                Message = $"Có {totalBooks} truyện trong thư viện",
                Type = "info",
                Timestamp = DateTime.Now.AddHours(-1),
                IsRead = false
            },
            new()
            {
                Message = $"{thisMonthUsers} người dùng mới đăng ký tháng này",
                Type = "success",
                Timestamp = DateTime.Now.AddHours(-3),
                IsRead = false
            },
            new()
            {
                Message = "Hệ thống hoạt động bình thường",
                Type = "success",
                Timestamp = DateTime.Now.AddDays(-1),
                IsRead = true
            }
        };

        var recentActivities = new List<RecentActivity>
        {
            new() { Action = "Cập nhật", Detail = "Dashboard được cập nhật lúc " + DateTime.Now.ToString("HH:mm"), Timestamp = DateTime.Now },
            new() { Action = "Thống kê", Detail = $"Có {totalBooks} truyện và {totalUsers} người dùng", Timestamp = DateTime.Now.AddMinutes(-5) }
        };

        var viewModel = new AdminDashboardViewModel
        {
            Stats = stats,
            Books = books,
            Notifications = notifications,
            RecentActivities = recentActivities
        };

        ViewData["IsAdmin"] = true;
        return View(viewModel);
    }

    [HttpGet]
    public async Task<IActionResult> Create(CancellationToken cancellationToken)
    {
        if (!await IsAdminAsync(cancellationToken))
        {
            return RedirectToAction("Index", "Home");
        }

        ViewData["IsAdmin"] = true;
        return View(await BuildBookViewModelAsync(new CreateBookViewModel(), cancellationToken));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreateBookViewModel model, CancellationToken cancellationToken)
    {
        if (!await IsAdminAsync(cancellationToken))
        {
            return RedirectToAction("Index", "Home");
        }

        if (model.PdfFile == null)
        {
            ModelState.AddModelError(nameof(model.PdfFile), "Vui lòng chọn file PDF.");
        }

        if (model.CoverImage == null)
        {
            ModelState.AddModelError(nameof(model.CoverImage), "Vui lòng chọn ảnh bìa.");
        }

        if (!ModelState.IsValid)
        {
            if (IsAjaxRequest())
            {
                Response.StatusCode = StatusCodes.Status400BadRequest;
                return Json(new { success = false, message = GetModelStateErrorMessage() });
            }

            ViewData["IsAdmin"] = true;
            return View(await BuildBookViewModelAsync(model, cancellationToken));
        }

        try
        {
            var book = await _adminBookService.CreateBookAsync(model, cancellationToken);
            TempData["AdminSuccessMessage"] = $"Thêm truyện \"{book.Title}\" thành công.";

            if (IsAjaxRequest())
            {
                return Json(new
                {
                    success = true,
                    redirectUrl = Url.Action("Read", "Home", new { id = book.Id }),
                    title = book.Title
                });
            }

            return RedirectToAction("Read", "Home", new { id = book.Id });
        }
        catch (InvalidOperationException ex)
        {
            if (IsAjaxRequest())
            {
                Response.StatusCode = StatusCodes.Status400BadRequest;
                return Json(new { success = false, message = ex.Message });
            }

            ModelState.AddModelError(string.Empty, ex.Message);
            ViewData["IsAdmin"] = true;
            return View(await BuildBookViewModelAsync(model, cancellationToken));
        }
        catch (Exception ex)
        {
            if (IsAjaxRequest())
            {
                Response.StatusCode = StatusCodes.Status500InternalServerError;
                return Json(new { success = false, message = $"Không thể tạo sách mới lúc này. Chi tiết: {ex.Message}" });
            }

            ModelState.AddModelError(string.Empty, ex.Message);
            ViewData["IsAdmin"] = true;
            return View(await BuildBookViewModelAsync(model, cancellationToken));
        }
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        if (!await IsAdminAsync(cancellationToken))
        {
            return RedirectToAction("Index", "Home");
        }

        var book = await _adminBookService.GetBookForEditAsync(id, cancellationToken);
        if (book == null)
        {
            return NotFound();
        }

        ViewData["IsAdmin"] = true;
        return View("Create", await BuildBookViewModelAsync(new CreateBookViewModel
        {
            Id = book.Id,
            Title = book.Title,
            Description = book.Introduction ?? string.Empty,
            Category = book.Category,
            Author = book.Author,
            ExistingPdfFileName = book.PdfFileName,
            ExistingCoverFileName = book.CoverImageFileName
        }, cancellationToken));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, CreateBookViewModel model, CancellationToken cancellationToken)
    {
        Console.WriteLine($"[Admin Edit] === START EDIT ===");
        Console.WriteLine($"[Admin Edit] id={id}, Model.Id={model.Id}");
        Console.WriteLine($"[Admin Edit] Title='{model.Title}', Author='{model.Author}', Category='{model.Category}'");
        Console.WriteLine($"[Admin Edit] PdfFile={model.PdfFile?.FileName}, CoverImage={model.CoverImage?.FileName}");

        if (!await IsAdminAsync(cancellationToken))
        {
            Console.WriteLine($"[Admin Edit] Not admin, redirecting to Home");
            return RedirectToAction("Index", "Home");
        }

        Console.WriteLine($"[Admin Edit] IsAdmin=True, proceeding with update");

        if (!ModelState.IsValid)
        {
            var errors = string.Join("; ", ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage));
            Console.WriteLine($"[Admin Edit] ModelState invalid: {errors}");

            ViewData["IsAdmin"] = true;
            return View("Create", await BuildBookViewModelAsync(model, cancellationToken));
        }

        try
        {
            Console.WriteLine($"[Admin Edit] Calling UpdateBookAsync with id={id}");
            var book = await _adminBookService.UpdateBookAsync(id, model, cancellationToken);

            if (book == null)
            {
                Console.WriteLine($"[Admin Edit] Book not found for id={id}");

                if (IsAjaxRequest())
                {
                    Response.StatusCode = StatusCodes.Status404NotFound;
                    return Json(new { success = false, message = "Không tìm thấy truyện." });
                }

                return NotFound();
            }

            Console.WriteLine($"[Admin Edit] Book updated: {book.Title}");
            TempData["AdminSuccessMessage"] = $"Cập nhật truyện \"{book.Title}\" thành công.";

            Console.WriteLine($"[Admin Edit] Redirecting to Home/Index");

            if (IsAjaxRequest())
            {
                return Json(new
                {
                    success = true,
                    redirectUrl = Url.Action("Index", "Home"),
                    title = book.Title
                });
            }

            return RedirectToAction("Index", "Home");
        }
        catch (InvalidOperationException ex)
        {
            Console.WriteLine($"[Admin Edit] InvalidOperationException: {ex.Message}");

            if (IsAjaxRequest())
            {
                Response.StatusCode = StatusCodes.Status400BadRequest;
                return Json(new { success = false, message = ex.Message });
            }

            ModelState.AddModelError(string.Empty, ex.Message);
            ViewData["IsAdmin"] = true;
            return View("Create", await BuildBookViewModelAsync(model, cancellationToken));
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[Admin Edit] Exception: {ex}");

            if (IsAjaxRequest())
            {
                Response.StatusCode = StatusCodes.Status500InternalServerError;
                return Json(new { success = false, message = $"Không thể cập nhật sách lúc này. Chi tiết: {ex.Message}" });
            }

            ModelState.AddModelError(string.Empty, $"Không thể cập nhật sách lúc này. Chi tiết: {ex.Message}");
            ViewData["IsAdmin"] = true;
            return View("Create", await BuildBookViewModelAsync(model, cancellationToken));
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        if (!await IsAdminAsync(cancellationToken))
        {
            return RedirectToAction("Index", "Home");
        }

        var deleted = await _adminBookService.DeleteBookAsync(id, cancellationToken);
        TempData["AdminSuccessMessage"] = deleted
            ? "Xóa truyện thành công."
            : "Không tìm thấy truyện để xóa.";

        return RedirectToAction(nameof(Index));
    }

    private async Task<bool> IsAdminAsync(CancellationToken cancellationToken)
    {
        if (!Request.Cookies.TryGetValue("zen_user_id", out var userIdValue) || !int.TryParse(userIdValue, out var userId))
        {
            Console.WriteLine("[Admin] No zen_user_id cookie found or invalid");
            return false;
        }

        Console.WriteLine($"[Admin] Checking admin for userId: {userId}");
        var isAdmin = await _adminBookService.IsAdminUserAsync(userId, cancellationToken);
        Console.WriteLine($"[Admin] IsAdmin result: {isAdmin}");
        return isAdmin;
    }

    private bool IsAjaxRequest()
    {
        return string.Equals(Request.Headers.XRequestedWith, "XMLHttpRequest", StringComparison.OrdinalIgnoreCase);
    }

    private string GetModelStateErrorMessage()
    {
        var errors = ModelState.Values
            .SelectMany(entry => entry.Errors)
            .Select(error => string.IsNullOrWhiteSpace(error.ErrorMessage) ? "Dữ liệu không hợp lệ." : error.ErrorMessage)
            .Distinct()
            .ToList();

        return errors.Count > 0
            ? string.Join(" ", errors)
            : "Dữ liệu upload chưa hợp lệ.";
    }
    private async Task<CreateBookViewModel> BuildBookViewModelAsync(CreateBookViewModel model, CancellationToken cancellationToken)
    {
        var categories = await _context.Categories
            .AsNoTracking()
            .OrderBy(category => category.CategoryName)
            .Select(category => category.CategoryName)
            .ToListAsync(cancellationToken);

        if (categories.Count == 0)
        {
            categories = await _context.Books
                .AsNoTracking()
                .Select(book => book.Category)
                .ToListAsync(cancellationToken);
        }

        if (!string.IsNullOrWhiteSpace(model.Category) &&
            !categories.Contains(model.Category, StringComparer.OrdinalIgnoreCase))
        {
            categories.Add(model.Category);
        }

        model.AvailableCategories = categories
            .Where(category => !string.IsNullOrWhiteSpace(category))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(category => category)
            .ToList();

        return model;
    }
}
