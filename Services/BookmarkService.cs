using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using ZenRead.Data;
using ZenRead.DTOs;
using ZenRead.Entities;

namespace ZenRead.Services;

public interface IBookmarkService
{
    Task<BookmarkPageDto> GetUserBookmarksAsync(int userId, string? filter, string? search, string sortBy);
    Task<BookmarkDto?> GetBookmarkByIdAsync(int bookmarkId, int userId);
    Task<BookmarkDto> CreateBookmarkAsync(int userId, CreateBookmarkRequest request);
    Task<BookmarkDto?> UpdateBookmarkAsync(int bookmarkId, int userId, UpdateBookmarkRequest request);
    Task<bool> DeleteBookmarkAsync(int bookmarkId, int userId);
    Task<Bookmark?> GetBookmarkEntityAsync(int bookmarkId, int userId);
}

public class BookmarkService : IBookmarkService
{
    private readonly AppDbContext _context;

    public BookmarkService(AppDbContext context)
    {
        _context = context;
    }

    public async Task<BookmarkPageDto> GetUserBookmarksAsync(int userId, string? filter, string? search, string sortBy)
    {
        return await ExecuteWithBookSchemaRetryAsync(async () =>
        {
            var normalizedFilter = TextSanitizer.NormalizeForComparison(filter);

            var query = _context.Bookmarks
                .Include(bm => bm.Book)
                .Include(bm => bm.User)
                    .ThenInclude(u => u!.Notes.Where(n => n.UserId == userId))
                .Where(bm => bm.UserId == userId)
                .AsQueryable();

            if (!string.IsNullOrEmpty(search))
            {
                var searchLower = search.ToLower();
                query = query.Where(bm =>
                    bm.Book!.Title.ToLower().Contains(searchLower) ||
                    bm.Book.Author.ToLower().Contains(searchLower));
            }

            var statusFilter = normalizedFilter switch
            {
                "dang doc" => "Reading",
                "da doc xong" => "Completed",
                "co audio" => null,
                "co ghi chu" => null,
                _ => null
            };

            if (!string.IsNullOrEmpty(statusFilter))
            {
                query = query.Where(bm => bm.Status == statusFilter);
            }

            if (normalizedFilter == "co ghi chu")
            {
                query = query.Where(bm => bm.User!.Notes.Any(n => n.BookId == bm.BookId));
            }

            var allBookmarks = await query.ToListAsync();

            var continueReading = allBookmarks
                .Where(bm => bm.Status == "Reading")
                .OrderByDescending(bm => bm.LastReadAt ?? bm.SavedAt)
                .Take(10)
                .ToList();

            var savedBooks = allBookmarks
                .Where(bm => bm.Status != "Reading")
                .OrderByDescending(bm => bm.SavedAt)
                .ToList();

            savedBooks = sortBy switch
            {
                "progress-desc" => savedBooks.OrderByDescending(bm => bm.ProgressPercent).ToList(),
                "title-asc" => savedBooks.OrderBy(bm => bm.Book!.Title).ToList(),
                _ => savedBooks.OrderByDescending(bm => bm.SavedAt).ToList()
            };

            if (normalizedFilter == "co audio")
            {
                savedBooks = savedBooks.Where(bm => bm.ProgressPercent > 0).ToList();
                continueReading = continueReading.Where(bm => bm.ProgressPercent > 0).ToList();
            }

            var totalSavedBooks = allBookmarks.Count;
            var continueReadingCount = allBookmarks.Count(bm => bm.Status == "Reading");
            var audioReadyCount = allBookmarks.Count(bm => bm.ProgressPercent > 0);
            var notesCount = allBookmarks.Count(bm => bm.User!.Notes.Any(n => n.BookId == bm.BookId));

            return new BookmarkPageDto(
                totalSavedBooks,
                continueReadingCount,
                audioReadyCount,
                notesCount,
                continueReading.Select(MapToBookmarkDto).ToList(),
                savedBooks.Select(MapToBookmarkDto).ToList()
            );
        });
    }

    public async Task<BookmarkDto?> GetBookmarkByIdAsync(int bookmarkId, int userId)
    {
        return await ExecuteWithBookSchemaRetryAsync(async () =>
        {
            var bookmark = await _context.Bookmarks
                .Include(bm => bm.Book)
                .Include(bm => bm.User)
                    .ThenInclude(u => u!.Notes.Where(n => n.UserId == userId))
                .FirstOrDefaultAsync(bm => bm.Id == bookmarkId && bm.UserId == userId);

            return bookmark == null ? null : MapToBookmarkDto(bookmark);
        });
    }

    public async Task<BookmarkDto> CreateBookmarkAsync(int userId, CreateBookmarkRequest request)
    {
        return await ExecuteWithBookSchemaRetryAsync(async () =>
        {
            var existing = await _context.Bookmarks
                .FirstOrDefaultAsync(bm => bm.UserId == userId && bm.BookId == request.BookId);

            if (existing != null)
            {
                existing.ProgressPercent = request.ProgressPercent;
                existing.Status = request.Status;
                existing.LastReadAt = DateTime.UtcNow;
                await _context.SaveChangesAsync();

                return (await GetBookmarkByIdAsync(existing.Id, userId))!;
            }

            var book = await _context.Books.FindAsync(request.BookId);
            if (book == null)
            {
                throw new InvalidOperationException("Book not found");
            }

            var bookmark = new Bookmark
            {
                UserId = userId,
                BookId = request.BookId,
                ProgressPercent = request.ProgressPercent,
                Status = request.Status,
                SavedAt = DateTime.UtcNow,
                LastReadAt = DateTime.UtcNow
            };

            _context.Bookmarks.Add(bookmark);
            await _context.SaveChangesAsync();

            return (await GetBookmarkByIdAsync(bookmark.Id, userId))!;
        });
    }

    public async Task<BookmarkDto?> UpdateBookmarkAsync(int bookmarkId, int userId, UpdateBookmarkRequest request)
    {
        return await ExecuteWithBookSchemaRetryAsync(async () =>
        {
            var bookmark = await _context.Bookmarks
                .Include(bm => bm.Book)
                .FirstOrDefaultAsync(bm => bm.Id == bookmarkId && bm.UserId == userId);

            if (bookmark == null)
            {
                return null;
            }

            if (request.ProgressPercent.HasValue)
            {
                bookmark.ProgressPercent = request.ProgressPercent.Value;
            }

            if (!string.IsNullOrEmpty(request.Status))
            {
                bookmark.Status = request.Status;
            }

            if (request.LastChapterNumber.HasValue)
            {
                bookmark.LastChapterNumber = request.LastChapterNumber.Value;
            }

            bookmark.LastReadAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();

            return await GetBookmarkByIdAsync(bookmarkId, userId);
        });
    }

    public async Task<bool> DeleteBookmarkAsync(int bookmarkId, int userId)
    {
        var bookmark = await _context.Bookmarks
            .FirstOrDefaultAsync(bm => bm.Id == bookmarkId && bm.UserId == userId);

        if (bookmark == null)
        {
            return false;
        }

        _context.Bookmarks.Remove(bookmark);
        await _context.SaveChangesAsync();
        return true;
    }

    public async Task<Bookmark?> GetBookmarkEntityAsync(int bookmarkId, int userId)
    {
        return await ExecuteWithBookSchemaRetryAsync(async () =>
            await _context.Bookmarks
                .Include(bm => bm.Book)
                .FirstOrDefaultAsync(bm => bm.Id == bookmarkId && bm.UserId == userId));
    }

    private BookmarkDto MapToBookmarkDto(Bookmark bookmark)
    {
        var book = bookmark.Book!;
        var statusLabel = bookmark.Status switch
        {
            "Reading" => "Đang đọc",
            "Completed" => "Đã đọc xong",
            "Unread" => "Chưa mở",
            _ => TextSanitizer.FixBrokenVietnamese(bookmark.Status)
        };

        var progressLabel = bookmark.Status == "Reading"
            ? $"Chương {bookmark.LastChapterNumber ?? 1} · {(book.ReadingTimeMinutes / 4)} phút"
            : "Tóm tắt hoàn chỉnh";

        var lastOpenedLabel = bookmark.LastReadAt.HasValue
            ? GetRelativeTimeLabel(bookmark.LastReadAt.Value)
            : "Lưu để đọc sau";

        var hasNotes = bookmark.User?.Notes?.Any(n => n.BookId == bookmark.BookId) ?? false;
        var noteSnippet = bookmark.User?.Notes?
            .Where(n => n.BookId == bookmark.BookId)
            .OrderByDescending(n => n.CreatedAt)
            .FirstOrDefault()?.Content;

        return new BookmarkDto(
            bookmark.Id,
            bookmark.BookId,
            TextSanitizer.FixBrokenVietnamese(book.Title),
            TextSanitizer.FixBrokenVietnamese(book.Author),
            TextSanitizer.FixBrokenVietnamese(book.Category),
            book.Rating,
            book.ReadingTimeMinutes,
            book.CoverGradient,
            book.CoverSvg,
            bookmark.ProgressPercent,
            statusLabel,
            progressLabel,
            lastOpenedLabel,
            bookmark.ProgressPercent > 0,
            hasNotes,
            string.IsNullOrWhiteSpace(noteSnippet) ? noteSnippet : TextSanitizer.FixBrokenVietnamese(noteSnippet),
            bookmark.SavedAt.Ticks.GetHashCode(),
            bookmark.SavedAt
        );
    }

    private static string GetRelativeTimeLabel(DateTime dateTime)
    {
        var diff = DateTime.UtcNow - dateTime;

        if (diff.TotalMinutes < 60)
        {
            return $"Đọc lại {diff.Minutes} phút trước";
        }

        if (diff.TotalHours < 24)
        {
            return $"Mở gần nhất {(int)diff.TotalHours} giờ trước";
        }

        if (diff.TotalDays < 7)
        {
            return $"Đọc lại {(int)diff.TotalDays} ngày trước";
        }

        if (diff.TotalDays < 30)
        {
            return $"Đã xem lại {(int)(diff.TotalDays / 7)} tuần trước";
        }

        return $"Đã lưu {dateTime:dd/MM/yyyy}";
    }

    private async Task<T> ExecuteWithBookSchemaRetryAsync<T>(Func<Task<T>> action)
    {
        try
        {
            return await action();
        }
        catch (SqlException ex) when (IsMissingColumnError(ex))
        {
            await DatabaseSchemaFixes.EnsureBookMediaColumnsAsync(_context);
            return await action();
        }
        catch (DbUpdateException ex) when (IsMissingColumnError(ex.GetBaseException()))
        {
            await DatabaseSchemaFixes.EnsureBookMediaColumnsAsync(_context);
            return await action();
        }
    }

    private static bool IsMissingColumnError(Exception exception)
    {
        if (exception is SqlException sqlException)
        {
            return sqlException.Number == 207 || sqlException.Message.Contains("Invalid column name", StringComparison.OrdinalIgnoreCase);
        }

        return exception.Message.Contains("Invalid column name", StringComparison.OrdinalIgnoreCase);
    }
}
