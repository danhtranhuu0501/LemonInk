using Microsoft.AspNetCore.Http;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using ZenRead.Data;
using ZenRead.Models;
using BookEntity = ZenRead.Entities.Book;
using CategoryEntity = ZenRead.Entities.Category;
using ChapterEntity = ZenRead.Entities.Chapter;

namespace ZenRead.Services;

public interface IAdminBookService
{
    Task<BookEntity> CreateBookAsync(CreateBookViewModel model, CancellationToken cancellationToken = default);
    Task<BookEntity?> GetBookForEditAsync(int id, CancellationToken cancellationToken = default);
    Task<BookEntity?> UpdateBookAsync(int id, CreateBookViewModel model, CancellationToken cancellationToken = default);
    Task<bool> DeleteBookAsync(int id, CancellationToken cancellationToken = default);
    Task<bool> IsAdminUserAsync(int userId, CancellationToken cancellationToken = default);
}

public class AdminBookService : IAdminBookService
{
    private static readonly string[] AllowedPdfExtensions = [".pdf"];
    private static readonly string[] AllowedImageExtensions = [".jpg", ".jpeg", ".png", ".webp"];
    private const long MaxPdfSizeBytes = 25 * 1024 * 1024;
    private const long MaxImageSizeBytes = 5 * 1024 * 1024;

    private readonly AppDbContext _context;
    private readonly IPdfService _pdfService;

    public AdminBookService(AppDbContext context, IPdfService pdfService)
    {
        _context = context;
        _pdfService = pdfService;
    }

    public async Task<BookEntity> CreateBookAsync(CreateBookViewModel model, CancellationToken cancellationToken = default)
    {
        ValidateUpload(model.PdfFile, AllowedPdfExtensions, MaxPdfSizeBytes, "File PDF", isRequired: true);
        ValidateUpload(model.CoverImage, AllowedImageExtensions, MaxImageSizeBytes, "Ảnh bìa", isRequired: true);

        var coverBytes = await ReadFileBytesAsync(model.CoverImage!, cancellationToken);
        var pdfBytes = await ReadFileBytesAsync(model.PdfFile!, cancellationToken);
        var pdfImport = ExtractPdfContentSafely(pdfBytes, model.PdfFile!.FileName, model.ChapterMarkers);

        var book = new BookEntity
        {
            Title = model.Title.Trim(),
            Author = model.Author.Trim(),
            Category = model.Category.Trim(),
            Introduction = string.IsNullOrWhiteSpace(model.Description) ? pdfImport.Introduction : model.Description.Trim(),
            CoverUrl = string.Empty,
            CoverGradient = string.Empty,
            CoverSvg = string.Empty,
            CoverImageFileName = Path.GetFileName(model.CoverImage!.FileName),
            CoverImageContentType = NormalizeContentType(model.CoverImage!.ContentType, "image/jpeg"),
            CoverImageData = coverBytes,
            PdfFileName = Path.GetFileName(model.PdfFile!.FileName),
            PdfContentType = NormalizeContentType(model.PdfFile!.ContentType, "application/pdf"),
            PdfData = pdfBytes,
            ExtractedText = pdfImport.ExtractedText,
            Rating = 0,
            ReadingTimeMinutes = pdfImport.ReadingTimeMinutes,
            IsFeatured = false,
            IsPublished = true,
            Views = 0,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            Chapters = pdfImport.Chapters.Select(chapter => new ChapterEntity
            {
                Number = chapter.Number,
                Title = chapter.Title,
                Content = chapter.Content,
                ReadingTimeMinutes = chapter.ReadingTimeMinutes
            }).ToList()
        };

        await EnsureCategoryExistsAsync(book.Category, cancellationToken);
        _context.Books.Add(book);
        await SaveChangesWithSchemaRetryAsync(cancellationToken);

        book.CoverUrl = $"/Media/Cover/{book.Id}";
        book.CoverGradient = BuildCoverBackground(book.CoverUrl);
        await SaveChangesWithSchemaRetryAsync(cancellationToken);

        return book;
    }

    public async Task<BookEntity?> GetBookForEditAsync(int id, CancellationToken cancellationToken = default)
    {
        return await _context.Books.FirstOrDefaultAsync(b => b.Id == id, cancellationToken);
    }

    public async Task<BookEntity?> UpdateBookAsync(int id, CreateBookViewModel model, CancellationToken cancellationToken = default)
    {
        Console.WriteLine($"[AdminBookService] UpdateBookAsync called with id={id}");

        var book = await _context.Books
            .Include(b => b.Chapters)
            .FirstOrDefaultAsync(b => b.Id == id, cancellationToken);

        if (book == null)
        {
            Console.WriteLine($"[AdminBookService] Book not found with id={id}");
            return null;
        }

        Console.WriteLine($"[AdminBookService] Found book: {book.Title}");

        // Validate file uploads (but don't require them for edit)
        ValidateUpload(model.PdfFile, AllowedPdfExtensions, MaxPdfSizeBytes, "File PDF", isRequired: false);
        ValidateUpload(model.CoverImage, AllowedImageExtensions, MaxImageSizeBytes, "Ảnh bìa", isRequired: false);

        // ALWAYS update basic info
        book.Title = model.Title.Trim();
        book.Author = model.Author.Trim();
        book.Category = model.Category.Trim();
        book.Introduction = string.IsNullOrWhiteSpace(model.Description)
            ? book.Introduction
            : model.Description.Trim();
        book.UpdatedAt = DateTime.UtcNow;

        await EnsureCategoryExistsAsync(book.Category, cancellationToken);

        Console.WriteLine($"[AdminBookService] Updated basic fields: Title={book.Title}, Author={book.Author}, Category={book.Category}");

        // Update cover image if new file uploaded
        if (model.CoverImage != null)
        {
            Console.WriteLine($"[AdminBookService] Updating cover image: {model.CoverImage.FileName}");
            var coverBytes = await ReadFileBytesAsync(model.CoverImage, cancellationToken);
            book.CoverImageFileName = Path.GetFileName(model.CoverImage.FileName);
            book.CoverImageContentType = NormalizeContentType(model.CoverImage.ContentType, "image/jpeg");
            book.CoverImageData = coverBytes;
        }

        // Update PDF if new file uploaded
        if (model.PdfFile != null)
        {
            Console.WriteLine($"[AdminBookService] Updating PDF: {model.PdfFile.FileName}");
            var pdfBytes = await ReadFileBytesAsync(model.PdfFile, cancellationToken);
            var pdfImport = ExtractPdfContentSafely(pdfBytes, model.PdfFile.FileName, model.ChapterMarkers);

            book.PdfFileName = Path.GetFileName(model.PdfFile.FileName);
            book.PdfContentType = NormalizeContentType(model.PdfFile.ContentType, "application/pdf");
            book.PdfData = pdfBytes;
            book.ExtractedText = pdfImport.ExtractedText;
            book.ReadingTimeMinutes = pdfImport.ReadingTimeMinutes;
            if (string.IsNullOrWhiteSpace(model.Description))
            {
                book.Introduction = pdfImport.Introduction;
            }

            // Replace chapters
            await ReplaceBookChaptersAsync(book, pdfImport.Chapters, cancellationToken);
        }

        // Always update cover URL/gradient
        book.CoverUrl = $"/Media/Cover/{book.Id}";
        book.CoverGradient = BuildCoverBackground(book.CoverUrl);

        // Save all changes
        await _context.SaveChangesAsync(cancellationToken);

        Console.WriteLine($"[AdminBookService] SaveChangesAsync completed for book: {book.Title}");
        Console.WriteLine($"[AdminBookService] Book Title in DB: {book.Title}, Author: {book.Author}");

        // Verify the update by reading from DB
        var updatedBook = await _context.Books.AsNoTracking().FirstOrDefaultAsync(b => b.Id == id, cancellationToken);
        if (updatedBook != null)
        {
            Console.WriteLine($"[AdminBookService] Verification - DB has: Title={updatedBook.Title}, Author={updatedBook.Author}");
        }

        return book;
    }

    public async Task<bool> DeleteBookAsync(int id, CancellationToken cancellationToken = default)
    {
        var book = await _context.Books.FirstOrDefaultAsync(b => b.Id == id, cancellationToken);
        if (book == null)
        {
            return false;
        }

        _context.Books.Remove(book);
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<bool> IsAdminUserAsync(int userId, CancellationToken cancellationToken = default)
    {
        if (userId <= 0)
        {
            return false;
        }

        return await _context.Users.AnyAsync(
            user => user.Id == userId && user.Role == "Admin",
            cancellationToken);
    }

    private async Task ReplaceBookChaptersAsync(BookEntity book, IReadOnlyList<PdfChapterDraft> chapterDrafts, CancellationToken cancellationToken)
    {
        if (book.Chapters.Count > 0)
        {
            _context.Chapters.RemoveRange(book.Chapters);
            book.Chapters.Clear();
            await SaveChangesWithSchemaRetryAsync(cancellationToken);
        }

        foreach (var chapterDraft in chapterDrafts)
        {
            book.Chapters.Add(new ChapterEntity
            {
                Number = chapterDraft.Number,
                Title = chapterDraft.Title,
                Content = chapterDraft.Content,
                ReadingTimeMinutes = chapterDraft.ReadingTimeMinutes
            });
        }
    }

    private async Task EnsureCategoryExistsAsync(string categoryName, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(categoryName))
        {
            return;
        }

        var normalizedCategoryName = categoryName.Trim();
        var categoryExists = await _context.Categories.AnyAsync(
            category => category.CategoryName == normalizedCategoryName,
            cancellationToken);

        if (categoryExists)
        {
            return;
        }

        _context.Categories.Add(new CategoryEntity
        {
            CategoryName = normalizedCategoryName,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        });

        await SaveChangesWithSchemaRetryAsync(cancellationToken);
    }

    private static void ValidateUpload(IFormFile? file, string[] allowedExtensions, long maxBytes, string fieldName, bool isRequired)
    {
        if (file == null || file.Length == 0)
        {
            if (isRequired)
            {
                throw new InvalidOperationException($"{fieldName} không hợp lệ.");
            }

            return;
        }

        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!allowedExtensions.Contains(extension))
        {
            throw new InvalidOperationException($"{fieldName} phải đúng định dạng cho phép.");
        }

        if (file.Length > maxBytes)
        {
            throw new InvalidOperationException($"{fieldName} vượt quá dung lượng cho phép.");
        }
    }

    private static async Task<byte[]> ReadFileBytesAsync(IFormFile file, CancellationToken cancellationToken)
    {
        await using var memoryStream = new MemoryStream();
        await file.CopyToAsync(memoryStream, cancellationToken);
        return memoryStream.ToArray();
    }

    private static string BuildCoverBackground(string coverUrl)
    {
        return $"linear-gradient(rgba(28, 32, 57, 0.14), rgba(28, 32, 57, 0.28)), url('{coverUrl}') center/cover no-repeat";
    }

    private static string NormalizeContentType(string? contentType, string fallback)
    {
        return string.IsNullOrWhiteSpace(contentType) ? fallback : contentType;
    }

    private PdfImportResult ExtractPdfContentSafely(byte[] pdfBytes, string fileName, string? chapterMarkers)
    {
        try
        {
            return _pdfService.ExtractBookContent(pdfBytes, fileName, chapterMarkers);
        }
        catch (InvalidOperationException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException($"Không thể xử lý file PDF \"{fileName}\". Hãy thử một file PDF khác hoặc kiểm tra nội dung file. Chi tiết: {ex.Message}");
        }
    }

    private async Task SaveChangesWithSchemaRetryAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (IsMissingColumnError(ex))
        {
            await DatabaseSchemaFixes.EnsureBookMediaColumnsAsync(_context, cancellationToken);
            await _context.SaveChangesAsync(cancellationToken);
        }
    }

    private static bool IsMissingColumnError(DbUpdateException exception)
    {
        var sqlException = exception.GetBaseException() as SqlException;
        return sqlException?.Number == 207 || exception.Message.Contains("Invalid column name", StringComparison.OrdinalIgnoreCase);
    }
}
