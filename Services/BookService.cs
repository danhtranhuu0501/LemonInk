using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using ZenRead.Data;
using ZenRead.DTOs;
using ZenRead.Entities;

namespace ZenRead.Services;

public interface IBookService
{
    Task<BookListDto> GetBooksAsync(string? category, string? search, string sortBy, int page, int pageSize);
    Task<BookDetailDto?> GetBookByIdAsync(int id);
    Task<List<BookDto>> GetFeaturedBooksAsync();
    Task<List<BookDto>> GetRecentBooksAsync(int count = 10);
    Task<List<BookDto>> SearchBooksAsync(string query);
    Task<Book?> GetBookEntityByIdAsync(int id);
    Task<List<string>> GetCategoriesAsync();
}

public class BookService : IBookService
{
    private readonly AppDbContext _context;

    public BookService(AppDbContext context)
    {
        _context = context;
    }

    public async Task<BookListDto> GetBooksAsync(string? category, string? search, string sortBy, int page, int pageSize)
    {
        var query = _context.Books
            .Where(b => b.IsPublished)
            .AsQueryable();

        if (!string.IsNullOrEmpty(category) && TextSanitizer.NormalizeForComparison(category) != "tat ca")
        {
            query = query.Where(b => b.Category == category);
        }

        if (!string.IsNullOrEmpty(search))
        {
            var searchLower = search.ToLower();
            query = query.Where(b =>
                b.Title.ToLower().Contains(searchLower) ||
                b.Author.ToLower().Contains(searchLower));
        }

        var totalCount = await query.CountAsync();

        query = sortBy switch
        {
            "rating-desc" => query.OrderByDescending(b => b.Rating),
            "time-asc" => query.OrderBy(b => b.ReadingTimeMinutes),
            "title-asc" => query.OrderBy(b => b.Title),
            _ => query.OrderByDescending(b => b.CreatedAt)
        };

        var books = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(b => new BookDto(
                b.Id,
                b.Title,
                b.Author,
                b.Category,
                b.Rating,
                b.ReadingTimeMinutes,
                b.CoverUrl,
                b.CoverGradient,
                b.CoverSvg,
                b.Introduction,
                b.IsFeatured,
                b.Views
            ))
            .ToListAsync();

        return new BookListDto(
            books.Select(SanitizeBookDto).ToList(),
            totalCount,
            page,
            pageSize,
            (int)Math.Ceiling(totalCount / (double)pageSize)
        );
    }

    public async Task<BookDetailDto?> GetBookByIdAsync(int id)
    {
        var book = await _context.Books
            .Include(b => b.Chapters.OrderBy(c => c.Number))
            .FirstOrDefaultAsync(b => b.Id == id && b.IsPublished);

        if (book == null)
        {
            return null;
        }

        book.Views++;
        await _context.SaveChangesAsync();

        var orderedChapters = book.Chapters
            .OrderBy(c => c.Number)
            .ToList();

        var tocChapter = orderedChapters.FirstOrDefault(IsTableOfContentsChapter);
        var readableChapters = orderedChapters
            .Where(c => tocChapter == null || c.Id != tocChapter.Id)
            .ToList();

        var preparedChapters = readableChapters
            .Select(c => new ChapterDto(
                c.Id,
                c.Number,
                TextSanitizer.FixBrokenVietnamese(c.Title),
                SanitizeChapterContentForReading(c.Number, c.Title, c.Content),
                c.ReadingTimeMinutes))
            .ToList();

        var preparedTableOfContents = tocChapter == null
            ? BuildGeneratedTableOfContents(preparedChapters)
            : new ChapterDto(
                tocChapter.Id,
                tocChapter.Number,
                TextSanitizer.FixBrokenVietnamese(tocChapter.Title),
                SanitizeChapterContentForReading(tocChapter.Number, tocChapter.Title, tocChapter.Content, removeLeadingHeading: false),
                tocChapter.ReadingTimeMinutes);

        return new BookDetailDto(
            book.Id,
            TextSanitizer.FixBrokenVietnamese(book.Title),
            TextSanitizer.FixBrokenVietnamese(book.Author),
            TextSanitizer.FixBrokenVietnamese(book.Category),
            book.Rating,
            book.ReadingTimeMinutes,
            book.CoverUrl,
            book.CoverGradient,
            book.CoverSvg,
            TextSanitizer.FixBrokenVietnamese(book.Introduction ?? string.Empty),
            preparedChapters,
            preparedTableOfContents,
            book.PdfData != null && book.PdfData.Length > 0,
            book.PdfFileName,
            new DateTimeOffset(book.UpdatedAt ?? book.CreatedAt).ToUnixTimeSeconds(),
            book.Views
        );
    }

    public async Task<List<BookDto>> GetFeaturedBooksAsync()
    {
        var books = await _context.Books
            .Where(b => b.IsPublished && b.IsFeatured)
            .OrderByDescending(b => b.Rating)
            .Take(9)
            .Select(b => new BookDto(
                b.Id,
                b.Title,
                b.Author,
                b.Category,
                b.Rating,
                b.ReadingTimeMinutes,
                b.CoverUrl,
                b.CoverGradient,
                b.CoverSvg,
                b.Introduction,
                b.IsFeatured,
                b.Views
            ))
            .ToListAsync();

        return books.Select(SanitizeBookDto).ToList();
    }

    public async Task<List<BookDto>> GetRecentBooksAsync(int count = 10)
    {
        var books = await _context.Books
            .Where(b => b.IsPublished)
            .OrderByDescending(b => b.CreatedAt)
            .Take(count)
            .Select(b => new BookDto(
                b.Id,
                b.Title,
                b.Author,
                b.Category,
                b.Rating,
                b.ReadingTimeMinutes,
                b.CoverUrl,
                b.CoverGradient,
                b.CoverSvg,
                b.Introduction,
                b.IsFeatured,
                b.Views
            ))
            .ToListAsync();

        return books.Select(SanitizeBookDto).ToList();
    }

    public async Task<List<BookDto>> SearchBooksAsync(string query)
    {
        var queryLower = query.ToLower();
        var books = await _context.Books
            .Where(b => b.IsPublished &&
                (b.Title.ToLower().Contains(queryLower) ||
                 b.Author.ToLower().Contains(queryLower) ||
                 b.Category.ToLower().Contains(queryLower)))
            .OrderByDescending(b => b.Rating)
            .Take(20)
            .Select(b => new BookDto(
                b.Id,
                b.Title,
                b.Author,
                b.Category,
                b.Rating,
                b.ReadingTimeMinutes,
                b.CoverUrl,
                b.CoverGradient,
                b.CoverSvg,
                b.Introduction,
                b.IsFeatured,
                b.Views
            ))
            .ToListAsync();

        return books.Select(SanitizeBookDto).ToList();
    }

    public async Task<Book?> GetBookEntityByIdAsync(int id)
    {
        return await _context.Books
            .Include(b => b.Chapters)
            .FirstOrDefaultAsync(b => b.Id == id);
    }

    public async Task<List<string>> GetCategoriesAsync()
    {
        var categories = await _context.Categories
            .AsNoTracking()
            .OrderBy(category => category.CategoryName)
            .Select(category => category.CategoryName)
            .ToListAsync();

        if (categories.Count == 0)
        {
            categories = await _context.Books
                .Where(b => b.IsPublished)
                .Select(b => b.Category)
                .ToListAsync();
        }

        return categories
            .Select(static category => TextSanitizer.FixBrokenVietnamese(category))
            .Where(static category => !string.IsNullOrWhiteSpace(category))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(static category => category)
            .ToList();
    }

    private static BookDto SanitizeBookDto(BookDto book)
    {
        return book with
        {
            Title = TextSanitizer.FixBrokenVietnamese(book.Title),
            Author = TextSanitizer.FixBrokenVietnamese(book.Author),
            Category = TextSanitizer.FixBrokenVietnamese(book.Category),
            Introduction = string.IsNullOrWhiteSpace(book.Introduction)
                ? book.Introduction
                : TextSanitizer.FixBrokenVietnamese(book.Introduction)
        };
    }

    private static bool IsTableOfContentsChapter(Chapter chapter)
    {
        var normalizedTitle = NormalizeForComparison(chapter.Title);
        if (normalizedTitle is "muc luc" or "noi dung" or "table of contents")
        {
            return true;
        }

        var normalizedContent = NormalizeForComparison(chapter.Content);
        return (normalizedContent.Contains("muc luc", StringComparison.Ordinal) ||
                normalizedContent.Contains("table of contents", StringComparison.Ordinal)) &&
               normalizedContent.Contains("chuong", StringComparison.Ordinal);
    }

    private static ChapterDto? BuildGeneratedTableOfContents(IReadOnlyList<ChapterDto> chapters)
    {
        if (chapters.Count == 0)
        {
            return null;
        }

        var listItems = chapters
            .Select(static chapter =>
                $"<li><a href=\"#chapter-{chapter.Number}\">Chương {chapter.Number}: {WebUtility.HtmlEncode(TextSanitizer.FixBrokenVietnamese(chapter.Title))}</a></li>")
            .ToList();

        var content = $"<ol>{string.Join(string.Empty, listItems)}</ol>";

        return new ChapterDto(
            0,
            0,
            "Mục lục",
            content,
            1);
    }

    private static string SanitizeChapterContentForReading(int chapterNumber, string title, string? content, bool removeLeadingHeading = true)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            return string.Empty;
        }

        var sanitized = TextSanitizer.FixBrokenVietnamese(content, trim: false).Trim();

        if (removeLeadingHeading)
        {
            for (var i = 0; i < 2; i++)
            {
                var leadingParagraph = Regex.Match(
                    sanitized,
                    @"^\s*<p>(?<body>.*?)</p>\s*",
                    RegexOptions.IgnoreCase | RegexOptions.Singleline);

                if (!leadingParagraph.Success)
                {
                    break;
                }

                var leadingText = StripHtml(WebUtility.HtmlDecode(leadingParagraph.Groups["body"].Value));
                if (!MatchesChapterHeading(leadingText, chapterNumber, title))
                {
                    break;
                }

                sanitized = sanitized[leadingParagraph.Length..].Trim();
            }
        }

        return NormalizeChapterHtmlForReading(sanitized);
    }

    private static bool MatchesChapterHeading(string value, int chapterNumber, string title)
    {
        var normalizedValue = NormalizeForComparison(value);
        var normalizedTitle = NormalizeForComparison(title);

        if (string.IsNullOrWhiteSpace(normalizedValue) || string.IsNullOrWhiteSpace(normalizedTitle))
        {
            return false;
        }

        if (normalizedValue == normalizedTitle)
        {
            return true;
        }

        return normalizedValue.EndsWith(normalizedTitle, StringComparison.Ordinal) &&
               (normalizedValue.StartsWith($"chuong {chapterNumber} ", StringComparison.Ordinal) ||
                normalizedValue.StartsWith($"chapter {chapterNumber} ", StringComparison.Ordinal) ||
                normalizedValue.StartsWith($"phan {chapterNumber} ", StringComparison.Ordinal) ||
                normalizedValue.StartsWith($"part {chapterNumber} ", StringComparison.Ordinal));
    }

    private static string NormalizeForComparison(string? value)
    {
        return TextSanitizer.NormalizeForComparison(value);
    }

    private static string NormalizeChapterHtmlForReading(string content)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            return string.Empty;
        }

        if (!ContainsRichMarkup(content))
        {
            var plainText = content
                .Replace("<br />", "\n", StringComparison.OrdinalIgnoreCase)
                .Replace("<br/>", "\n", StringComparison.OrdinalIgnoreCase)
                .Replace("<br>", "\n", StringComparison.OrdinalIgnoreCase);

            plainText = Regex.Replace(plainText, @"</p>\s*<p[^>]*>", "\n\n", RegexOptions.IgnoreCase);
            plainText = Regex.Replace(plainText, @"</?p[^>]*>", string.Empty, RegexOptions.IgnoreCase);
            plainText = WebUtility.HtmlDecode(plainText);
            return TextSanitizer.ConvertPlainTextToHtml(plainText);
        }

        return Regex.Replace(
            content,
            @"(?<=>)([^<]+)(?=<)",
            static match => WebUtility.HtmlEncode(TextSanitizer.JoinWrappedLines(WebUtility.HtmlDecode(match.Value))),
            RegexOptions.Singleline);
    }

    private static bool ContainsRichMarkup(string content)
    {
        return Regex.IsMatch(content, @"<(?!/?(?:p|br)\b)[^>]+>", RegexOptions.IgnoreCase);
    }

    private static string StripHtml(string value)
    {
        var text = Regex.Replace(value, "<.*?>", " ");
        text = WebUtility.HtmlDecode(text);
        text = TextSanitizer.FixBrokenVietnamese(text, trim: false);
        text = Regex.Replace(text, @"\s+", " ").Trim();
        return text;
    }
}
