using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Caching.Memory;
using ZenRead.Data;
using ZenRead.DTOs;
using ZenRead.Entities;

namespace ZenRead.Services;

public interface IAIService
{
    Task<AiSummaryResponse?> GetStoredSummaryAsync(int bookId, CancellationToken cancellationToken = default);
    Task<AiSummaryResponse> SummarizeBookAsync(int bookId, CancellationToken cancellationToken = default);
    Task<AiChatResponse> ChatAsync(AiChatRequest request, CancellationToken cancellationToken = default);
}

public class AIService : IAIService
{
    private const int MaxSummaryContextCharacters = 14000;
    private const int MaxSummaryIntroductionCharacters = 1800;
    private const int MaxSummaryChapterTitleCount = 28;
    private const int MaxSummaryExcerptCount = 8;
    private const int MaxSummaryExcerptCharacters = 900;
    private const int MaxSummaryOutputTokens = 1800;

    private const int MaxChatContextCharacters = 5200;
    private const int MaxChatIntroductionCharacters = 700;
    private const int MaxChatChapterTitleCount = 12;
    private const int MaxChatExcerptCount = 4;
    private const int MaxChatExcerptCharacters = 520;
    private const int MaxChatHistoryMessages = 6;
    private const int MaxChatHistoryMessageCharacters = 280;
    private const int MaxChatQuestionCharacters = 500;
    private const int MaxChatOutputTokens = 420;

    private static readonly TimeSpan SummaryCacheDuration = TimeSpan.FromHours(12);
    private static readonly TimeSpan SummaryCacheSlidingDuration = TimeSpan.FromHours(2);

    private static readonly HashSet<string> ChatKeywordStopWords = new(StringComparer.Ordinal)
    {
        "la", "gi", "the", "nao", "mot", "nhung", "cac", "cua", "trong",
        "cho", "toi", "ban", "hay", "voi", "duoc", "khong", "co", "ve",
        "nay", "kia", "do", "roi", "thi", "neu", "khi", "tai", "sao",
        "nhu", "giup", "giai", "thich", "tom", "tat", "cuon", "sach", "truyen"
    };

    private readonly AppDbContext _context;
    private readonly IBookService _bookService;
    private readonly IGeminiService _geminiService;
    private readonly IMemoryCache _memoryCache;

    public AIService(AppDbContext context, IBookService bookService, IGeminiService geminiService, IMemoryCache memoryCache)
    {
        _context = context;
        _bookService = bookService;
        _geminiService = geminiService;
        _memoryCache = memoryCache;
    }

    public async Task<AiSummaryResponse?> GetStoredSummaryAsync(int bookId, CancellationToken cancellationToken = default)
    {
        var book = await GetBookAsync(bookId);
        if (book == null)
        {
            return null;
        }

        var context = BuildBookSummaryContext(book);
        var contextHash = BuildSummaryContextHash(context);
        var cacheKey = BuildSummaryCacheKey(book.Id, contextHash);

        if (_memoryCache.TryGetValue(cacheKey, out AiSummaryResponse? cachedSummary) &&
            cachedSummary != null &&
            !IsMalformedSummary(cachedSummary) &&
            !IsEmptySummary(cachedSummary))
        {
            return cachedSummary;
        }

        if (!TryGetStoredSummary(book, contextHash, out var storedSummary))
        {
            return null;
        }

        _memoryCache.Set(
            cacheKey,
            storedSummary,
            new MemoryCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = SummaryCacheDuration,
                SlidingExpiration = SummaryCacheSlidingDuration
            });

        return storedSummary;
    }

    public async Task<AiSummaryResponse> SummarizeBookAsync(int bookId, CancellationToken cancellationToken = default)
    {
        var book = await GetBookAsync(bookId);
        if (book == null)
        {
            throw new KeyNotFoundException("Khong tim thay truyen.");
        }

        var context = BuildBookSummaryContext(book);
        var contextHash = BuildSummaryContextHash(context);
        var cacheKey = BuildSummaryCacheKey(book.Id, contextHash);
        if (_memoryCache.TryGetValue(cacheKey, out AiSummaryResponse? cachedSummary) && cachedSummary != null)
        {
            if (!IsMalformedSummary(cachedSummary) && !IsEmptySummary(cachedSummary))
            {
                return cachedSummary;
            }

            _memoryCache.Remove(cacheKey);
        }

        if (TryGetStoredSummary(book, contextHash, out var storedSummary))
        {
            _memoryCache.Set(
                cacheKey,
                storedSummary,
                new MemoryCacheEntryOptions
                {
                    AbsoluteExpirationRelativeToNow = SummaryCacheDuration,
                    SlidingExpiration = SummaryCacheSlidingDuration
                });

            return storedSummary;
        }

        var systemPrompt = "Ban la tro ly AI cho ung dung doc sach. Chi duoc su dung du lieu da cung cap. Hay viet bang tieng Viet tu nhien, goi hinh, mach lac nhu dang ke lai cuon sach cho nguoi chua doc, nhung tuyet doi khong duoc tu bo sung chi tiet khong co trong du lieu. Neu thieu du lieu, phai noi ro phan nao chua du thong tin.";

        var userPrompt = $"""
        Tom tat cuon sach sau thanh JSON dung schema.
        Rang buoc:
        - shortSummary: 3-5 cau, toi da 520 ky tu.
        - fullSummary: 6-10 doan van, tong do dai toi da 4200 ky tu.
        - fullSummary phai duoc viet theo kieu ke lai tac pham song dong, cuon hut, tao cam giac nhu dang doc ban rut gon cua cuon sach.
        - fullSummary phai di theo tien trinh cau chuyen, uu tien dung thu tu thoi gian va thu tu chuong neu du lieu cho phep.
        - fullSummary phai mo ta ro boi canh: thoi gian, dia diem, khong khi, moi truong xa hoi neu co dau hieu trong du lieu.
        - fullSummary phai gioi thieu nhan vat chinh va nhan vat phu quan trong, neu duoc vai tro, dac diem, tinh cach, moi quan he va dong co hanh dong.
        - fullSummary phai neu mo dau, dien bien, cac bien co quan trong, nut that, cao trao va ket thuc neu du lieu co. Neu khong thay ket thuc thi phai noi ro la du lieu hien co chua day du den doan ket.
        - fullSummary nen nhac den chi tiet dac sac, hinh anh, tinh tiet dang nho bang loi ke gian tiep neu co, nhung khong duoc che them.
        - fullSummary nen rut ra am huong, thong diep hoac y nghia tong the cua cau chuyen neu co du lieu de suy ra.
        - fullSummary phai tach thanh nhieu doan, moi doan cach nhau bang mot dong trong.
        - fullSummary phai mach lac, chi tiet, logic, giau khong khi truyen, nhung van co dong va de doc.
        - mainCharacters: toi da 10 muc. Uu tien nhan vat chinh va nhan vat phu quan trong. Neu sach khong co nhan vat ro rang, liet ke chu de hoac chu the chinh.
        - genre: 1 cum ngan.
        - highlights: 3-5 y tom tat cac diem chinh nhat, moi y toi da 220 ky tu.
        Khong them markdown hay giai thich.

        Du lieu sach:
        {context}
        """;

        var schema = new
        {
            type = "object",
            properties = new
            {
                shortSummary = new
                {
                    type = "string",
                    maxLength = 520
                },
                fullSummary = new
                {
                    type = "string",
                    maxLength = 4200
                },
                mainCharacters = new
                {
                    type = "array",
                    items = new
                    {
                        type = "string",
                        maxLength = 80
                    },
                    maxItems = 10
                },
                genre = new
                {
                    type = "string",
                    maxLength = 80
                },
                highlights = new
                {
                    type = "array",
                    items = new
                    {
                        type = "string",
                        maxLength = 220
                    },
                    minItems = 3,
                    maxItems = 5
                }
            },
            required = new[] { "shortSummary", "fullSummary", "mainCharacters", "genre", "highlights" }
        };

        var responseText = await _geminiService.GenerateTextAsync(
            systemPrompt,
            new[]
            {
                new GeminiTurn("user", userPrompt)
            },
            jsonMode: true,
            responseJsonSchema: schema,
            maxOutputTokens: MaxSummaryOutputTokens,
            temperature: 0.35,
            thinkingBudget: 0,
            cancellationToken: cancellationToken);

        var summary = NormalizeSummary(ParseSummary(responseText), book);
        await PersistSummaryAsync(book, contextHash, summary, cancellationToken);

        _memoryCache.Set(
            cacheKey,
            summary,
            new MemoryCacheEntryOptions
            {
                AbsoluteExpirationRelativeToNow = SummaryCacheDuration,
                SlidingExpiration = SummaryCacheSlidingDuration
            });

        return summary;
    }

    public async Task<AiChatResponse> ChatAsync(AiChatRequest request, CancellationToken cancellationToken = default)
    {
        var question = CleanChatText(request.Question, MaxChatQuestionCharacters);
        if (string.IsNullOrWhiteSpace(question))
        {
            throw new InvalidOperationException("Vui long nhap cau hoi.");
        }

        var book = await GetBookAsync(request.BookId);
        if (book == null)
        {
            throw new KeyNotFoundException("Khong tim thay truyen.");
        }

        var context = BuildBookChatContext(book, question);
        var systemPrompt = "Ban la tro ly AI cho trang doc sach. Chi tra loi dua tren du lieu sach duoc cung cap. Uu tien thong tin lien quan truc tiep den cau hoi. Tra loi bang tieng Viet tu nhien, ngan gon, ro rang. Neu du lieu khong co cau tra loi thi noi ro la chua co thong tin.";

        var turns = new List<GeminiTurn>
        {
            new("user", $"Du lieu sach hien tai:\n{context}")
        };

        turns.AddRange(BuildChatHistoryTurns(request.History, question));
        turns.Add(new GeminiTurn("user", question));

        var responseText = await _geminiService.GenerateTextAsync(
            systemPrompt,
            turns,
            maxOutputTokens: MaxChatOutputTokens,
            temperature: 0.3,
            cancellationToken: cancellationToken);

        return new AiChatResponse(CleanChatResponse(responseText));
    }

    private async Task<Book?> GetBookAsync(int bookId)
    {
        return await _bookService.GetBookEntityByIdAsync(bookId);
    }

    private bool TryGetStoredSummary(Book book, string contextHash, out AiSummaryResponse summary)
    {
        summary = CreateEmptySummary();

        if (string.IsNullOrWhiteSpace(book.AiSummaryContextHash) ||
            !string.Equals(book.AiSummaryContextHash, contextHash, StringComparison.Ordinal))
        {
            return false;
        }

        var storedSummary = new AiSummaryResponse(
            book.AiShortSummary ?? string.Empty,
            book.AiFullSummary ?? string.Empty,
            DeserializeSummaryList(book.AiMainCharactersJson),
            book.AiSummaryGenre ?? string.Empty,
            DeserializeSummaryList(book.AiHighlightsJson));

        if (IsEmptySummary(storedSummary) || IsMalformedSummary(storedSummary))
        {
            return false;
        }

        summary = NormalizeSummary(storedSummary, book);
        return !IsEmptySummary(summary) && !IsMalformedSummary(summary);
    }

    private async Task PersistSummaryAsync(Book book, string contextHash, AiSummaryResponse summary, CancellationToken cancellationToken)
    {
        book.AiShortSummary = CleanTextField(summary.ShortSummary, 520);
        book.AiFullSummary = CleanMultilineTextField(summary.FullSummary, 4200);
        book.AiMainCharactersJson = SerializeSummaryList(summary.MainCharacters, 10, 80);
        book.AiSummaryGenre = CleanTextField(summary.Genre, 80);
        book.AiHighlightsJson = SerializeSummaryList(summary.Highlights, 5, 220);
        book.AiSummaryContextHash = contextHash;
        book.AiSummaryGeneratedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);
    }

    private static AiSummaryResponse ParseSummary(string responseText)
    {
        var cleaned = ExtractJsonPayload(responseText);

        if (TryParseSummaryJson(cleaned, out var parsedSummary))
        {
            return parsedSummary;
        }

        if (TryRecoverSummaryFromMalformedPayload(cleaned, out var recoveredSummary))
        {
            return recoveredSummary;
        }

        return CreateEmptySummary();
    }

    private static AiSummaryResponse NormalizeSummary(AiSummaryResponse summary, Book book)
    {
        var shortSummary = CleanTextField(summary.ShortSummary, 520);
        if (LooksLikeStructuredPayload(shortSummary))
        {
            shortSummary = string.Empty;
        }

        if (string.IsNullOrWhiteSpace(shortSummary))
        {
            shortSummary = CleanTextField(StripHtml(book.Introduction ?? string.Empty), 520);
        }

        if (string.IsNullOrWhiteSpace(shortSummary))
        {
            shortSummary = "Chua co du lieu de tom tat cuon sach nay.";
        }

        var fullSummary = CleanMultilineTextField(summary.FullSummary, 4200);
        if (LooksLikeStructuredPayload(fullSummary))
        {
            fullSummary = string.Empty;
        }

        if (string.IsNullOrWhiteSpace(fullSummary))
        {
            fullSummary = BuildFallbackFullSummary(book, shortSummary, summary.MainCharacters);
        }

        var genre = CleanTextField(summary.Genre, 80);
        if (LooksLikeStructuredPayload(genre))
        {
            genre = string.Empty;
        }

        if (string.IsNullOrWhiteSpace(genre))
        {
            genre = CleanTextField(book.Category, 80);
        }

        var mainCharacters = NormalizeSummaryList(summary.MainCharacters, 10, 80);
        var highlights = NormalizeSummaryList(summary.Highlights, 5, 220);

        if (highlights.Count == 0)
        {
            var introHighlight = CleanTextField(StripHtml(book.Introduction ?? string.Empty), 220);
            if (!string.IsNullOrWhiteSpace(introHighlight))
            {
                highlights.Add(introHighlight);
            }
        }

        return new AiSummaryResponse(shortSummary, fullSummary, mainCharacters, genre, highlights);
    }

    private static List<string> ReadStringArray(JsonElement root, string propertyName)
    {
        if (!root.TryGetProperty(propertyName, out var element) || element.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        return element.EnumerateArray()
            .Select(item => item.GetString())
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Select(value => value!.Trim())
            .ToList();
    }

    private static bool TryParseSummaryJson(string cleaned, out AiSummaryResponse summary)
    {
        try
        {
            using var doc = JsonDocument.Parse(cleaned);
            var root = doc.RootElement;

            var shortSummary = root.TryGetProperty("shortSummary", out var summaryEl) ? summaryEl.GetString() ?? string.Empty : string.Empty;
            var fullSummary = root.TryGetProperty("fullSummary", out var fullSummaryEl) ? fullSummaryEl.GetString() ?? string.Empty : string.Empty;
            var genre = root.TryGetProperty("genre", out var genreEl) ? genreEl.GetString() ?? string.Empty : string.Empty;
            var mainCharacters = ReadStringArray(root, "mainCharacters");
            var highlights = ReadStringArray(root, "highlights");

            summary = new AiSummaryResponse(shortSummary, fullSummary, mainCharacters, genre, highlights);
            return true;
        }
        catch
        {
            summary = CreateEmptySummary();
            return false;
        }
    }

    private static bool TryRecoverSummaryFromMalformedPayload(string cleaned, out AiSummaryResponse summary)
    {
        var shortSummary = ExtractLooseStringField(cleaned, "shortSummary");
        var fullSummary = ExtractLooseStringField(cleaned, "fullSummary");
        var genre = ExtractLooseStringField(cleaned, "genre");
        var mainCharacters = ExtractLooseStringArray(cleaned, "mainCharacters");
        var highlights = ExtractLooseStringArray(cleaned, "highlights");

        var recovered = new AiSummaryResponse(
            shortSummary,
            fullSummary,
            mainCharacters,
            genre,
            highlights);

        if (IsEmptySummary(recovered))
        {
            summary = CreateEmptySummary();
            return false;
        }

        summary = recovered;
        return true;
    }

    private static string ExtractLooseStringField(string cleaned, string fieldName)
    {
        if (string.IsNullOrWhiteSpace(cleaned))
        {
            return string.Empty;
        }

        var patterns = new[]
        {
            $"\"{fieldName}\"\\s*:\\s*\"(?<value>(?:\\\\.|[^\"])*)\"",
            $"{fieldName}\\s*:\\s*\"(?<value>(?:\\\\.|[^\"])*)\""
        };

        foreach (var pattern in patterns)
        {
            var match = Regex.Match(cleaned, pattern, RegexOptions.Singleline | RegexOptions.CultureInvariant);
            if (!match.Success)
            {
                continue;
            }

            var rawValue = match.Groups["value"].Value;
            if (string.IsNullOrWhiteSpace(rawValue))
            {
                continue;
            }

            return Regex.Unescape(rawValue).Trim();
        }

        return string.Empty;
    }

    private static List<string> ExtractLooseStringArray(string cleaned, string fieldName)
    {
        if (string.IsNullOrWhiteSpace(cleaned))
        {
            return [];
        }

        var patterns = new[]
        {
            $"\"{fieldName}\"\\s*:\\s*\\[(?<value>.*?)\\]",
            $"{fieldName}\\s*:\\s*\\[(?<value>.*?)\\]"
        };

        foreach (var pattern in patterns)
        {
            var match = Regex.Match(cleaned, pattern, RegexOptions.Singleline | RegexOptions.CultureInvariant);
            if (!match.Success)
            {
                continue;
            }

            var block = match.Groups["value"].Value;
            if (string.IsNullOrWhiteSpace(block))
            {
                continue;
            }

            var values = Regex.Matches(block, "\"(?<item>(?:\\\\.|[^\"])*)\"", RegexOptions.Singleline | RegexOptions.CultureInvariant)
                .Select(item => Regex.Unescape(item.Groups["item"].Value).Trim())
                .Where(item => !string.IsNullOrWhiteSpace(item))
                .ToList();

            if (values.Count > 0)
            {
                return values;
            }
        }

        return [];
    }

    private static bool IsMalformedSummary(AiSummaryResponse summary)
    {
        return LooksLikeStructuredPayload(summary.ShortSummary)
            || LooksLikeStructuredPayload(summary.FullSummary)
            || LooksLikeStructuredPayload(summary.Genre);
    }

    private static bool IsEmptySummary(AiSummaryResponse summary)
    {
        return string.IsNullOrWhiteSpace(summary.ShortSummary)
            && string.IsNullOrWhiteSpace(summary.FullSummary)
            && string.IsNullOrWhiteSpace(summary.Genre)
            && summary.MainCharacters.Count == 0
            && summary.Highlights.Count == 0;
    }

    private static AiSummaryResponse CreateEmptySummary()
    {
        return new AiSummaryResponse(string.Empty, string.Empty, [], string.Empty, []);
    }

    private static List<string> DeserializeSummaryList(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<List<string>>(json) ?? [];
        }
        catch
        {
            return [];
        }
    }

    private static string SerializeSummaryList(IEnumerable<string> values, int maxItems, int maxItemLength)
    {
        var normalizedValues = NormalizeSummaryList(values, maxItems, maxItemLength);
        return JsonSerializer.Serialize(normalizedValues);
    }

    private static bool LooksLikeStructuredPayload(string? value)
    {
        var cleaned = TextSanitizer.FixBrokenVietnamese(value);
        if (string.IsNullOrWhiteSpace(cleaned))
        {
            return false;
        }

        var trimmed = cleaned.TrimStart();
        if (trimmed.StartsWith('{') || trimmed.StartsWith('['))
        {
            return true;
        }

        var normalized = TextSanitizer.NormalizeForComparison(cleaned);
        return normalized.Contains("shortsummary", StringComparison.Ordinal)
            || normalized.Contains("fullsummary", StringComparison.Ordinal)
            || normalized.Contains("maincharacters", StringComparison.Ordinal)
            || normalized.Contains("highlights", StringComparison.Ordinal);
    }

    private static string BuildSummaryContextHash(string context)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(context));
        return Convert.ToHexString(hash);
    }

    private static string BuildBookSummaryContext(Book book)
    {
        var sections = new List<string>
        {
            $"Ten sach: {CleanTextField(book.Title, 200)}",
            $"Tac gia: {CleanTextField(book.Author, 120)}",
            $"The loai: {CleanTextField(book.Category, 80)}"
        };

        var introduction = CleanTextField(StripHtml(book.Introduction ?? string.Empty), MaxSummaryIntroductionCharacters);
        if (!string.IsNullOrWhiteSpace(introduction))
        {
            sections.Add($"Gioi thieu:\n{introduction}");
        }

        var orderedChapters = book.Chapters
            .OrderBy(chapter => chapter.Number)
            .ToList();

        if (orderedChapters.Count > 0)
        {
            sections.Add(BuildChapterOutlineSection(orderedChapters, MaxSummaryChapterTitleCount));

            var excerpts = BuildRepresentativeChapterExcerpts(
                orderedChapters,
                MaxSummaryExcerptCount,
                MaxSummaryExcerptCharacters);

            if (excerpts.Count > 0)
            {
                sections.Add("Trich doan dai dien:\n" + string.Join(Environment.NewLine + Environment.NewLine, excerpts));
            }
        }
        else if (!string.IsNullOrWhiteSpace(book.ExtractedText))
        {
            var excerpts = BuildRepresentativeTextExcerpts(
                book.ExtractedText,
                MaxSummaryExcerptCount,
                MaxSummaryExcerptCharacters);

            if (excerpts.Count > 0)
            {
                sections.Add("Trich doan dai dien:\n" + string.Join(Environment.NewLine + Environment.NewLine, excerpts));
            }
        }

        return Truncate(string.Join(Environment.NewLine + Environment.NewLine, sections), MaxSummaryContextCharacters);
    }

    private static string BuildBookChatContext(Book book, string question)
    {
        var sections = new List<string>
        {
            $"Ten sach: {CleanTextField(book.Title, 200)}",
            $"Tac gia: {CleanTextField(book.Author, 120)}",
            $"The loai: {CleanTextField(book.Category, 80)}"
        };

        var introduction = CleanTextField(StripHtml(book.Introduction ?? string.Empty), MaxChatIntroductionCharacters);
        if (!string.IsNullOrWhiteSpace(introduction))
        {
            sections.Add($"Gioi thieu:\n{introduction}");
        }

        var orderedChapters = book.Chapters
            .OrderBy(chapter => chapter.Number)
            .ToList();

        if (orderedChapters.Count > 0)
        {
            sections.Add(BuildChapterOutlineSection(orderedChapters, MaxChatChapterTitleCount));

            var focusedExcerpts = BuildQuestionFocusedChapterExcerpts(
                orderedChapters,
                question,
                MaxChatExcerptCount,
                MaxChatExcerptCharacters);

            if (focusedExcerpts.Count == 0)
            {
                focusedExcerpts = BuildRepresentativeChapterExcerpts(
                    orderedChapters,
                    MaxChatExcerptCount,
                    MaxChatExcerptCharacters);
            }

            if (focusedExcerpts.Count > 0)
            {
                sections.Add("Doan lien quan nhat:\n" + string.Join(Environment.NewLine + Environment.NewLine, focusedExcerpts));
            }
        }
        else if (!string.IsNullOrWhiteSpace(book.ExtractedText))
        {
            var focusedExcerpts = BuildQuestionFocusedTextExcerpts(
                book.ExtractedText,
                question,
                MaxChatExcerptCount,
                MaxChatExcerptCharacters);

            if (focusedExcerpts.Count == 0)
            {
                focusedExcerpts = BuildRepresentativeTextExcerpts(
                    book.ExtractedText,
                    MaxChatExcerptCount,
                    MaxChatExcerptCharacters);
            }

            if (focusedExcerpts.Count > 0)
            {
                sections.Add("Doan lien quan nhat:\n" + string.Join(Environment.NewLine + Environment.NewLine, focusedExcerpts));
            }
        }

        return Truncate(string.Join(Environment.NewLine + Environment.NewLine, sections), MaxChatContextCharacters);
    }

    private static List<GeminiTurn> BuildChatHistoryTurns(List<AiChatMessageDto>? history, string currentQuestion)
    {
        if (history is not { Count: > 0 })
        {
            return [];
        }

        var preparedHistory = history
            .Select(message => new
            {
                Role = NormalizeHistoryRole(message.Role),
                Content = CleanChatText(message.Content, MaxChatHistoryMessageCharacters)
            })
            .Where(message => !string.IsNullOrWhiteSpace(message.Content))
            .ToList();

        if (preparedHistory.Count == 0)
        {
            return [];
        }

        var normalizedQuestion = TextSanitizer.NormalizeForComparison(currentQuestion);
        var lastMessage = preparedHistory[^1];
        if (lastMessage.Role == "user" &&
            TextSanitizer.NormalizeForComparison(lastMessage.Content) == normalizedQuestion)
        {
            preparedHistory.RemoveAt(preparedHistory.Count - 1);
        }

        return preparedHistory
            .TakeLast(MaxChatHistoryMessages)
            .Select(message => new GeminiTurn(message.Role, message.Content))
            .ToList();
    }

    private static string NormalizeHistoryRole(string? role)
    {
        return string.Equals(role?.Trim(), "assistant", StringComparison.OrdinalIgnoreCase)
            ? "assistant"
            : "user";
    }

    private static string BuildChapterOutlineSection(IReadOnlyList<Chapter> orderedChapters, int maxTitleCount)
    {
        var selectedChapters = SelectEvenlyDistributedItems(orderedChapters, maxTitleCount);
        var lines = new List<string>
        {
            $"Tong so chuong: {orderedChapters.Count}"
        };

        lines.AddRange(selectedChapters.Select(chapter =>
            $"- Chuong {chapter.Number}: {CleanTextField(chapter.Title, 120)}"));

        return "Cau truc chuong:\n" + string.Join(Environment.NewLine, lines);
    }

    private static List<string> BuildRepresentativeChapterExcerpts(
        IReadOnlyList<Chapter> orderedChapters,
        int maxExcerptCount,
        int maxExcerptCharacters)
    {
        var chaptersWithContent = orderedChapters
            .Where(chapter => !string.IsNullOrWhiteSpace(chapter.Content))
            .ToList();

        if (chaptersWithContent.Count == 0)
        {
            return [];
        }

        var selectedChapters = SelectEvenlyDistributedItems(chaptersWithContent, maxExcerptCount);
        var excerpts = new List<string>();

        foreach (var chapter in selectedChapters)
        {
            var excerpt = BuildRepresentativeExcerpt(
                StripHtml(chapter.Content ?? string.Empty),
                chapter.Title,
                maxExcerptCharacters);

            if (string.IsNullOrWhiteSpace(excerpt))
            {
                continue;
            }

            excerpts.Add($"- Chuong {chapter.Number}: {CleanTextField(chapter.Title, 120)}\n{excerpt}");
        }

        return excerpts;
    }

    private static List<string> BuildRepresentativeTextExcerpts(
        string extractedText,
        int maxExcerptCount,
        int maxExcerptCharacters)
    {
        var paragraphs = TextSanitizer.BuildDisplayParagraphs(extractedText)
            .Where(paragraph => paragraph.Length >= 80)
            .ToList();

        if (paragraphs.Count == 0)
        {
            var fallback = CleanTextField(extractedText, maxExcerptCharacters);
            return string.IsNullOrWhiteSpace(fallback) ? [] : [fallback];
        }

        return SelectEvenlyDistributedItems(paragraphs, maxExcerptCount)
            .Select(paragraph => CleanTextField(paragraph, maxExcerptCharacters))
            .Where(paragraph => !string.IsNullOrWhiteSpace(paragraph))
            .ToList();
    }

    private static List<string> BuildQuestionFocusedChapterExcerpts(
        IReadOnlyList<Chapter> orderedChapters,
        string question,
        int maxExcerptCount,
        int maxExcerptCharacters)
    {
        var keywords = ExtractQuestionKeywords(question);
        if (keywords.Count == 0)
        {
            return [];
        }

        var candidates = new List<(int Score, int ChapterNumber, string Title, string Excerpt)>();

        foreach (var chapter in orderedChapters)
        {
            var title = CleanTextField(chapter.Title, 120);
            var content = StripHtml(chapter.Content ?? string.Empty);
            if (string.IsNullOrWhiteSpace(content))
            {
                continue;
            }

            var titleScore = ScoreTextForKeywords(title, keywords) * 3;
            var paragraphs = TextSanitizer.BuildDisplayParagraphs(content)
                .Where(paragraph => paragraph.Length >= 40)
                .ToList();

            if (paragraphs.Count == 0)
            {
                paragraphs = [content];
            }

            var bestScore = 0;
            var bestExcerpt = string.Empty;

            foreach (var paragraph in paragraphs)
            {
                var paragraphScore = ScoreTextForKeywords(paragraph, keywords);
                var totalScore = titleScore + paragraphScore;
                if (totalScore <= bestScore)
                {
                    continue;
                }

                bestScore = totalScore;
                bestExcerpt = CleanTextField(paragraph, maxExcerptCharacters);
            }

            if (bestScore > 0 && !string.IsNullOrWhiteSpace(bestExcerpt))
            {
                candidates.Add((bestScore, chapter.Number, title, bestExcerpt));
            }
        }

        return candidates
            .OrderByDescending(candidate => candidate.Score)
            .ThenBy(candidate => candidate.ChapterNumber)
            .Take(maxExcerptCount)
            .Select(candidate => $"- Chuong {candidate.ChapterNumber}: {candidate.Title}\n{candidate.Excerpt}")
            .ToList();
    }

    private static List<string> BuildQuestionFocusedTextExcerpts(
        string extractedText,
        string question,
        int maxExcerptCount,
        int maxExcerptCharacters)
    {
        var keywords = ExtractQuestionKeywords(question);
        if (keywords.Count == 0)
        {
            return [];
        }

        var paragraphs = TextSanitizer.BuildDisplayParagraphs(extractedText)
            .Where(paragraph => paragraph.Length >= 40)
            .ToList();

        if (paragraphs.Count == 0)
        {
            return [];
        }

        return paragraphs
            .Select((paragraph, index) => new
            {
                Index = index,
                Score = ScoreTextForKeywords(paragraph, keywords),
                Excerpt = CleanTextField(paragraph, maxExcerptCharacters)
            })
            .Where(candidate => candidate.Score > 0 && !string.IsNullOrWhiteSpace(candidate.Excerpt))
            .OrderByDescending(candidate => candidate.Score)
            .ThenBy(candidate => candidate.Index)
            .Take(maxExcerptCount)
            .Select(candidate => candidate.Excerpt)
            .ToList();
    }

    private static List<string> ExtractQuestionKeywords(string question)
    {
        return TextSanitizer.NormalizeForComparison(question)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(keyword => keyword.Length >= 3 && !ChatKeywordStopWords.Contains(keyword))
            .Distinct(StringComparer.Ordinal)
            .Take(12)
            .ToList();
    }

    private static int ScoreTextForKeywords(string? text, IReadOnlyCollection<string> keywords)
    {
        var normalizedText = TextSanitizer.NormalizeForComparison(text);
        if (string.IsNullOrWhiteSpace(normalizedText))
        {
            return 0;
        }

        var score = 0;
        foreach (var keyword in keywords)
        {
            if (!normalizedText.Contains(keyword, StringComparison.Ordinal))
            {
                continue;
            }

            score += keyword.Length switch
            {
                >= 6 => 3,
                >= 4 => 2,
                _ => 1
            };
        }

        return score;
    }

    private static string BuildRepresentativeExcerpt(string text, string title, int maxExcerptCharacters)
    {
        var paragraphs = TextSanitizer.BuildDisplayParagraphs(text)
            .Where(paragraph => paragraph.Length >= 40)
            .ToList();

        if (paragraphs.Count == 0)
        {
            return CleanTextField(text, maxExcerptCharacters);
        }

        var normalizedTitle = TextSanitizer.NormalizeForComparison(title);
        var selectedParts = new List<string>();
        var currentLength = 0;

        foreach (var paragraph in paragraphs)
        {
            var cleanedParagraph = CleanTextField(paragraph, maxExcerptCharacters);
            if (string.IsNullOrWhiteSpace(cleanedParagraph))
            {
                continue;
            }

            var normalizedParagraph = TextSanitizer.NormalizeForComparison(cleanedParagraph);
            if (normalizedParagraph == normalizedTitle || normalizedParagraph.StartsWith("chuong ", StringComparison.Ordinal))
            {
                continue;
            }

            selectedParts.Add(cleanedParagraph);
            currentLength += cleanedParagraph.Length + 1;

            if (currentLength >= maxExcerptCharacters)
            {
                break;
            }
        }

        if (selectedParts.Count == 0)
        {
            return CleanTextField(paragraphs[0], maxExcerptCharacters);
        }

        return Truncate(string.Join(" ", selectedParts), maxExcerptCharacters);
    }

    private static string StripHtml(string value)
    {
        var text = Regex.Replace(value, "<.*?>", " ");
        text = TextSanitizer.FixBrokenVietnamese(text, trim: false);
        text = Regex.Replace(text, @"\s+", " ").Trim();
        return text;
    }

    private static string Truncate(string value, int maxLength)
    {
        if (value.Length <= maxLength)
        {
            return value;
        }

        return value[..maxLength].TrimEnd() + "...";
    }

    private static string CleanTextField(string? value, int maxLength)
    {
        var cleaned = TextSanitizer.FixBrokenVietnamese(value);
        if (string.IsNullOrWhiteSpace(cleaned))
        {
            return string.Empty;
        }

        cleaned = Regex.Replace(cleaned, @"\s+", " ", RegexOptions.CultureInvariant).Trim();
        return Truncate(cleaned, maxLength);
    }

    private static string CleanMultilineTextField(string? value, int maxLength)
    {
        var cleaned = TextSanitizer.FixBrokenVietnamese(value, trim: false);
        if (string.IsNullOrWhiteSpace(cleaned))
        {
            return string.Empty;
        }

        cleaned = cleaned.Replace("\r\n", "\n");
        cleaned = Regex.Replace(cleaned, @"[ \t]+", " ", RegexOptions.CultureInvariant);
        cleaned = Regex.Replace(cleaned, @"\n{3,}", "\n\n", RegexOptions.CultureInvariant).Trim();

        return Truncate(cleaned, maxLength);
    }

    private static string CleanChatText(string? value, int maxLength)
    {
        var cleaned = TextSanitizer.FixBrokenVietnamese(value);
        if (string.IsNullOrWhiteSpace(cleaned))
        {
            return string.Empty;
        }

        cleaned = Regex.Replace(cleaned, @"\s+", " ", RegexOptions.CultureInvariant).Trim();
        return Truncate(cleaned, maxLength);
    }

    private static string CleanChatResponse(string value)
    {
        var cleaned = TextSanitizer.FixBrokenVietnamese(StripCodeFences(value), trim: false).Trim();
        cleaned = Regex.Replace(cleaned, @"\n{3,}", Environment.NewLine + Environment.NewLine, RegexOptions.CultureInvariant);
        return cleaned;
    }

    private static List<string> NormalizeSummaryList(IEnumerable<string> values, int maxItems, int maxItemLength)
    {
        return values
            .Select(value => CleanTextField(value, maxItemLength))
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(maxItems)
            .ToList();
    }

    private static List<T> SelectEvenlyDistributedItems<T>(IReadOnlyList<T> items, int maxItems)
    {
        if (items.Count <= maxItems)
        {
            return items.ToList();
        }

        if (maxItems <= 1)
        {
            return [items[0]];
        }

        var indexes = new SortedSet<int>();
        for (var i = 0; i < maxItems; i++)
        {
            var ratio = i / (double)(maxItems - 1);
            var index = (int)Math.Round(ratio * (items.Count - 1));
            indexes.Add(index);
        }

        return indexes
            .Select(index => items[index])
            .ToList();
    }

    private static string BuildSummaryCacheKey(int bookId, string contextHash)
    {
        return $"ai-summary:v7:{bookId}:{contextHash}";
    }

    private static string StripCodeFences(string value)
    {
        var trimmed = value.Trim();
        if (trimmed.StartsWith("```"))
        {
            trimmed = Regex.Replace(trimmed, "^```(?:json)?\\s*|\\s*```$", string.Empty, RegexOptions.Singleline).Trim();
        }

        return trimmed;
    }

    private static string ExtractJsonPayload(string value)
    {
        var cleaned = StripCodeFences(value);
        var objectStart = cleaned.IndexOf('{');
        var objectEnd = cleaned.LastIndexOf('}');

        if (objectStart >= 0 && objectEnd > objectStart)
        {
            return cleaned.Substring(objectStart, objectEnd - objectStart + 1);
        }

        return cleaned;
    }

    private static string BuildFallbackFullSummary(Book book, string shortSummary, IEnumerable<string> mainCharacters)
    {
        var paragraphs = new List<string>();

        var title = CleanTextField(book.Title, 200);
        var author = CleanTextField(book.Author, 120);
        var category = CleanTextField(book.Category, 80);
        var openingParts = new List<string>();

        if (!string.IsNullOrWhiteSpace(title))
        {
            openingParts.Add($"\"{title}\"");
        }

        if (!string.IsNullOrWhiteSpace(category))
        {
            openingParts.Add($"la mot tac pham thuoc the loai {category.ToLowerInvariant()}");
        }

        if (!string.IsNullOrWhiteSpace(author))
        {
            openingParts.Add($"gan voi ten tuoi {author}");
        }

        if (openingParts.Count > 0)
        {
            paragraphs.Add(string.Join(" ", openingParts) + ".");
        }

        if (!string.IsNullOrWhiteSpace(shortSummary))
        {
            paragraphs.Add($"Mach truyen tong quat co the hinh dung nhu sau: {shortSummary}");
        }

        var introduction = CleanTextField(StripHtml(book.Introduction ?? string.Empty), 1200);
        if (!string.IsNullOrWhiteSpace(introduction) &&
            !string.Equals(introduction, shortSummary, StringComparison.OrdinalIgnoreCase))
        {
            paragraphs.Add($"Tu phan gioi thieu va du lieu hien co, cau chuyen mo ra boi boi canh va nhung tinh tiet sau: {introduction}");
        }

        var characterList = NormalizeSummaryList(mainCharacters, 10, 80);
        if (characterList.Count > 0)
        {
            paragraphs.Add($"Nhung nhan vat hoac chu the noi bat xuat hien trong du lieu gom: {string.Join(", ", characterList)}. Day la nhung diem tua chinh de theo doi dien bien tac pham.");
        }

        var chapterTitles = book.Chapters
            .OrderBy(chapter => chapter.Number)
            .Select(chapter => CleanTextField(chapter.Title, 120))
            .Where(titleValue => !string.IsNullOrWhiteSpace(titleValue))
            .Take(8)
            .ToList();

        if (chapterTitles.Count > 0)
        {
            paragraphs.Add($"Cau truc cac chuong cho thay nhip phat trien cua tac pham di qua cac moc noi dung nhu: {string.Join("; ", chapterTitles)}.");
        }

        if (paragraphs.Count == 0)
        {
            paragraphs.Add("Chua co du lieu day du de tao ban tom tat sach chi tiet va song dong cho tac pham nay.");
        }

        return string.Join(Environment.NewLine + Environment.NewLine, paragraphs);
    }
}
