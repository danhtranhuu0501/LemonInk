using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ZenRead.Data;
using ZenRead.DTOs;

namespace ZenRead.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Admin")]
public class AdminController : ControllerBase
{
    private readonly AppDbContext _context;

    public AdminController(AppDbContext context)
    {
        _context = context;
    }

    [HttpGet("dashboard")]
    public async Task<ActionResult<ApiResponse<AdminDashboardDto>>> GetDashboard()
    {
        var totalBooks = await _context.Books.CountAsync();
        var totalUsers = await _context.Users.CountAsync();
        var avgRating = totalBooks > 0 ? await _context.Books.AverageAsync(b => b.Rating) : 0;
        var monthlyReads = await _context.Bookmarks.CountAsync(bm => 
            bm.LastReadAt >= DateTime.UtcNow.AddDays(-30));
        var completedReads = await _context.Bookmarks.CountAsync(bm => bm.Status == "Completed");
        var completionRate = totalUsers > 0 ? (decimal)completedReads / totalUsers * 100 : 0;
        
        // Mock growth percent (calculate from actual user growth)
        var lastMonthUsers = await _context.Users.CountAsync(u => 
            u.CreatedAt >= DateTime.UtcNow.AddDays(-60) && u.CreatedAt < DateTime.UtcNow.AddDays(-30));
        var thisMonthUsers = await _context.Users.CountAsync(u => 
            u.CreatedAt >= DateTime.UtcNow.AddDays(-30));
        var growthPercent = lastMonthUsers > 0 ? (decimal)(thisMonthUsers - lastMonthUsers) / lastMonthUsers * 100 : 0;

        var stats = new DashboardStatsDto(
            totalBooks,
            totalUsers,
            Math.Round(avgRating, 2),
            monthlyReads,
            Math.Round(growthPercent, 2),
            Math.Round(completionRate, 2)
        );

        var books = await _context.Books
            .OrderByDescending(b => b.Views)
            .Take(10)
            .Select(b => new BookRowDto(
                b.Id,
                b.Title,
                b.Author,
                b.Rating,
                b.IsPublished ? "Published" : "Draft",
                b.CreatedAt,
                b.Views
            ))
            .ToListAsync();

        // Mock notifications
        var notifications = new List<NotificationDto>
        {
            new("Sách mới được thêm vào thư viện", "info", DateTime.UtcNow.AddHours(-2), false),
            new("10 người dùng mới đăng ký tuần này", "success", DateTime.UtcNow.AddHours(-5), true),
            new("Cập nhật nội dung sách thành công", "success", DateTime.UtcNow.AddDays(-1), true),
        };

        // Mock recent activities
        var recentActivities = new List<RecentActivityDto>
        {
            new("Người dùng mới", "john@example.com đăng ký", DateTime.UtcNow.AddMinutes(-30)),
            new("Bookmark mới", "Atomic Habits được đánh dấu", DateTime.UtcNow.AddHours(-1)),
            new("Sách hoàn thành", "Sapiens đã đọc xong", DateTime.UtcNow.AddHours(-2)),
            new("Đăng nhập", "Google user đăng nhập", DateTime.UtcNow.AddHours(-3)),
        };

        var dashboard = new AdminDashboardDto(stats, books, notifications, recentActivities);
        
        return Ok(new ApiResponse<AdminDashboardDto>(true, null, dashboard));
    }

    [HttpGet("books")]
    public async Task<ActionResult<ApiResponse<List<BookRowDto>>>> GetBooks()
    {
        var books = await _context.Books
            .OrderByDescending(b => b.CreatedAt)
            .Select(b => new BookRowDto(
                b.Id,
                b.Title,
                b.Author,
                b.Rating,
                b.IsPublished ? "Published" : "Draft",
                b.CreatedAt,
                b.Views
            ))
            .ToListAsync();

        return Ok(new ApiResponse<List<BookRowDto>>(true, null, books));
    }

    [HttpGet("users")]
    public async Task<ActionResult<ApiResponse<object>>> GetUsers([FromQuery] int page = 1, [FromQuery] int pageSize = 20)
    {
        var users = await _context.Users
            .OrderByDescending(u => u.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(u => new
            {
                u.Id,
                u.Email,
                u.FullName,
                u.Role,
                u.CreatedAt,
                u.LastLoginAt,
                BookmarkCount = u.Bookmarks.Count,
                NoteCount = u.Notes.Count
            })
            .ToListAsync();

        var totalCount = await _context.Users.CountAsync();

        return Ok(new ApiResponse<object>(true, null, new
        {
            Users = users,
            TotalCount = totalCount,
            Page = page,
            PageSize = pageSize,
            TotalPages = (int)Math.Ceiling(totalCount / (double)pageSize)
        }));
    }
}
