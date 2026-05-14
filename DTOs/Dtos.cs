namespace ZenRead.DTOs;

// ============ AUTH DTOs ============
public record RegisterRequest(
    string FullName,
    string Email,
    string Password
);

public record LoginRequest(
    string Email,
    string Password
);

public record AuthResponse(
    int UserId,
    string Email,
    string FullName,
    string Role,
    string AccessToken,
    string RefreshToken
);

public record RefreshTokenRequest(string RefreshToken);

public record UserDto(
    int Id,
    string Email,
    string FullName,
    string Role,
    DateTime CreatedAt
);

public record ExternalLoginRequest(string Provider); // "google" or "apple"

// ============ BOOK DTOs ============
public record BookDto(
    int Id,
    string Title,
    string Author,
    string Category,
    decimal Rating,
    int ReadingTimeMinutes,
    string? CoverUrl,
    string? CoverGradient,
    string? CoverSvg,
    string? Introduction,
    bool IsFeatured,
    int Views
);

public record BookDetailDto(
    int Id,
    string Title,
    string Author,
    string Category,
    decimal Rating,
    int ReadingTimeMinutes,
    string? CoverUrl,
    string? CoverGradient,
    string? CoverSvg,
    string Introduction,
    List<ChapterDto> Chapters,
    ChapterDto? TableOfContents,
    bool HasPdf,
    string? PdfFileName,
    long MediaVersion,
    int Views
);

public record ChapterDto(
    int Id,
    int Number,
    string Title,
    string? Content,
    int ReadingTimeMinutes
);

public record BookListDto(
    List<BookDto> Books,
    int TotalCount,
    int Page,
    int PageSize,
    int TotalPages
);

// ============ BOOKMARK DTOs ============
public record BookmarkDto(
    int Id,
    int BookId,
    string BookTitle,
    string BookAuthor,
    string Category,
    decimal Rating,
    int ReadingTimeMinutes,
    string? CoverGradient,
    string? CoverSvg,
    int ProgressPercent,
    string Status,
    string ProgressLabel,
    string LastOpenedLabel,
    bool HasAudio,
    bool HasNotes,
    string? NoteSnippet,
    int OrderIndex,
    DateTime SavedAt
);

public record BookmarkPageDto(
    int TotalSavedBooks,
    int ContinueReadingCount,
    int AudioReadyCount,
    int NotesCount,
    List<BookmarkDto> ContinueReading,
    List<BookmarkDto> SavedBooks
);

public record CreateBookmarkRequest(
    int BookId,
    int ProgressPercent = 0,
    string Status = "Reading"
);

public record UpdateBookmarkRequest(
    int? ProgressPercent,
    string? Status,
    int? LastChapterNumber
);

// ============ NOTE DTOs ============
public record NoteDto(
    int Id,
    int BookId,
    string BookTitle,
    int? ChapterNumber,
    string Content,
    DateTime CreatedAt,
    DateTime? UpdatedAt
);

public record CreateNoteRequest(
    int BookId,
    int? ChapterNumber,
    string Content
);

public record UpdateNoteRequest(string Content);

// ============ ADMIN DTOs ============
public record DashboardStatsDto(
    int TotalBooks,
    int TotalUsers,
    decimal AvgRating,
    int MonthlyReads,
    decimal GrowthPercent,
    decimal CompletionRate
);

public record BookRowDto(
    int Id,
    string Title,
    string Author,
    decimal Rating,
    string Status,
    DateTime DateAdded,
    int Views
);

public record NotificationDto(
    string Message,
    string Type,
    DateTime Timestamp,
    bool IsRead
);

public record RecentActivityDto(
    string Action,
    string Detail,
    DateTime Timestamp
);

public record AdminDashboardDto(
    DashboardStatsDto Stats,
    List<BookRowDto> Books,
    List<NotificationDto> Notifications,
    List<RecentActivityDto> RecentActivities
);

// ============ LIBRARY DTOs ============
public record LibraryDto(
    string Greeting,
    List<string> Categories,
    List<BookDto> FeaturedBooks,
    List<BookDto> RecentBooks
);

// ============ API RESPONSE WRAPPER ============
public record ApiResponse<T>(
    bool Success,
    string? Message,
    T? Data
);

public record ApiErrorResponse(
    bool Success,
    string Message,
    string? Details = null
);
