using Microsoft.AspNetCore.Mvc;
using ZenRead.DTOs;
using ZenRead.Models;
using ZenRead.Services;

namespace ZenRead.Controllers;

public class HomeController : Controller
{
    private readonly IAIService _aiService;
    private readonly IBookService _bookService;
    private readonly IBookmarkService _bookmarkService;

    public HomeController(IAIService aiService, IBookService bookService, IBookmarkService bookmarkService)
    {
        _aiService = aiService;
        _bookService = bookService;
        _bookmarkService = bookmarkService;
    }

    public async Task<IActionResult> Index()
    {
        var userId = GetUserIdFromCookie();

        var featuredBooks = await _bookService.GetFeaturedBooksAsync();
        var recentBooks = await _bookService.GetRecentBooksAsync(9);
        var categories = await _bookService.GetCategoriesAsync();

        List<BookmarkItem>? continueReadingBookmarks = null;
        if (userId > 0)
        {
            var bookmarkPage = await _bookmarkService.GetUserBookmarksAsync(userId, "Đang đọc", null, "default");
            continueReadingBookmarks = bookmarkPage.ContinueReading.Select(MapToBookmarkItem).ToList();
        }

        var viewModel = new LibraryViewModel
        {
            Greeting = GetGreeting(),
            Categories = new List<string> { "Tất cả" }.Concat(categories).ToList(),
            FeaturedBooks = featuredBooks.Select(MapToBookCard).ToList(),
            RecentBooks = recentBooks.Select(MapToBookCard).ToList(),
            ContinueReadingBookmarks = continueReadingBookmarks ?? new List<BookmarkItem>()
        };

        return View(viewModel);
    }

    public async Task<IActionResult> Read(int id = 1)
    {
        var book = await _bookService.GetBookByIdAsync(id);

        if (book == null)
        {
            return NotFound();
        }

        var cachedAiSummary = await _aiService.GetStoredSummaryAsync(id);

        var readingTimeMinutes = book.ReadingTimeMinutes > 0
            ? book.ReadingTimeMinutes
            : (book.HasPdf ? 15 : 0);

        var viewModel = new BookSummary
        {
            Id = book.Id,
            Title = book.Title,
            Author = book.Author,
            CoverUrl = book.CoverUrl ?? "/images/book-default.svg",
            Category = book.Category,
            Rating = book.Rating,
            ReadingTimeMinutes = readingTimeMinutes,
            Introduction = book.Introduction,
            HasPdf = book.HasPdf,
            PdfUrl = book.HasPdf ? $"/Media/Pdf/{book.Id}?v={book.MediaVersion}" : string.Empty,
            PdfFileName = book.PdfFileName,
            MediaVersion = book.MediaVersion,
            HasTableOfContents = book.TableOfContents != null,
            TableOfContentsTitle = book.TableOfContents?.Title ?? "Mục lục",
            TableOfContentsContent = book.TableOfContents?.Content ?? string.Empty,
            CachedAiSummary = cachedAiSummary,
            Chapters = book.Chapters.Select(c => new Chapter
            {
                Number = c.Number,
                Title = c.Title,
                Content = c.Content ?? string.Empty,
                ReadingTimeMinutes = c.ReadingTimeMinutes
            }).ToList()
        };

        return View(viewModel);
    }

    public async Task<IActionResult> Library(string? category = null, string? search = null, string sort = "default", int page = 1)
    {
        var result = await _bookService.GetBooksAsync(category, search, sort, page, 12);
        var categories = await _bookService.GetCategoriesAsync();
        var books = result.Books.Select(MapToBookCard).ToList();

        ViewBag.TotalCount = result.TotalCount;
        ViewBag.Page = result.Page;
        ViewBag.TotalPages = result.TotalPages;
        ViewBag.CurrentCategory = category;
        ViewBag.CurrentSearch = search;
        ViewBag.CurrentSort = sort;

        return View(new LibraryPageViewModel
        {
            Books = books,
            Categories = new List<string> { "Táº¥t cáº£" }.Concat(categories).ToList()
        });
    }

    public async Task<IActionResult> Bookmarks(string? filter = null, string? search = null, string sort = "default")
    {
        var userId = GetUserIdFromCookie();

        if (userId == 0)
        {
            return RedirectToAction("Login", "Account");
        }

        var bookmarkPage = await _bookmarkService.GetUserBookmarksAsync(userId, filter, search, sort);

        var viewModel = new BookmarkPageViewModel
        {
            TotalSavedBooks = bookmarkPage.TotalSavedBooks,
            ContinueReadingCount = bookmarkPage.ContinueReadingCount,
            AudioReadyCount = bookmarkPage.AudioReadyCount,
            NotesCount = bookmarkPage.NotesCount,
            Filters = new List<string> { "Tất cả", "Đang đọc", "Đã đọc xong", "Có audio", "Có ghi chú" },
            ContinueReading = bookmarkPage.ContinueReading.Select(MapToBookmarkItem).ToList(),
            SavedBooks = bookmarkPage.SavedBooks.Select(MapToBookmarkItem).ToList()
        };

        return View(viewModel);
    }

    [HttpPost]
    public async Task<IActionResult> SaveBookmark([FromBody] CreateBookmarkRequest request)
    {
        var userId = GetUserIdFromCookie();

        if (userId == 0)
        {
            return Unauthorized(new ApiErrorResponse(false, "Vui lòng đăng nhập để lưu truyện."));
        }

        if (request.BookId <= 0)
        {
            return BadRequest(new ApiErrorResponse(false, "BookId không hợp lệ."));
        }

        try
        {
            var bookmark = await _bookmarkService.CreateBookmarkAsync(userId, request);
            return Ok(new ApiResponse<BookmarkDto>(true, "Đã lưu vào danh sách đánh dấu.", bookmark));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new ApiErrorResponse(false, ex.Message));
        }
    }

    public IActionResult Settings()
    {
        return View();
    }

    private int GetUserIdFromCookie()
    {
        if (Request.Cookies.TryGetValue("zen_user_id", out var userIdStr) && int.TryParse(userIdStr, out var userId))
        {
            return userId;
        }

        return 0;
    }

    private static string GetGreeting()
    {
        var hour = DateTime.Now.Hour;
        if (hour < 12) return "Chào buổi sáng";
        if (hour < 18) return "Chào buổi chiều";
        return "Chào buổi tối";
    }

    private static BookCard MapToBookCard(BookDto book)
    {
        return new BookCard
        {
            Id = book.Id,
            Title = book.Title,
            Author = book.Author,
            Category = book.Category,
            Rating = book.Rating,
            ReadingTimeMinutes = book.ReadingTimeMinutes,
            CoverGradient = book.CoverGradient ?? "linear-gradient(135deg, #667eea 0%, #764ba2 100%)",
            CoverSvg = book.CoverSvg ?? ""
        };
    }

    private static BookmarkItem MapToBookmarkItem(BookmarkDto bookmark)
    {
        return new BookmarkItem
        {
            Id = bookmark.Id,
            BookId = bookmark.BookId,
            Title = bookmark.BookTitle,
            Author = bookmark.BookAuthor,
            Category = bookmark.Category,
            Rating = bookmark.Rating,
            ReadingTimeMinutes = bookmark.ReadingTimeMinutes,
            CoverGradient = bookmark.CoverGradient ?? "linear-gradient(135deg, #667eea 0%, #764ba2 100%)",
            CoverSvg = bookmark.CoverSvg ?? "",
            ProgressPercent = bookmark.ProgressPercent,
            StatusLabel = bookmark.Status,
            ProgressLabel = bookmark.ProgressLabel,
            LastOpenedLabel = bookmark.LastOpenedLabel,
            HasAudio = bookmark.HasAudio,
            HasNotes = bookmark.HasNotes,
            NoteSnippet = bookmark.NoteSnippet ?? "",
            OrderIndex = bookmark.OrderIndex
        };
    }
}
