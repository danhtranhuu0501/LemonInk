using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using UglyToad.PdfPig;
using UglyToad.PdfPig.DocumentLayoutAnalysis.WordExtractor;

namespace ZenRead.Services;

public interface IPdfService
{
    PdfImportResult ExtractBookContent(byte[] pdfBytes, string fileName);
    PdfImportResult ExtractBookContent(byte[] pdfBytes, string fileName, string? chapterMarkers);
}

public sealed record PdfImportResult(
    string Introduction,
    string ExtractedText,
    IReadOnlyList<PdfChapterDraft> Chapters,
    int ReadingTimeMinutes,
    int PageCount
);

public sealed record PdfChapterDraft(
    int Number,
    string Title,
    string Content,
    int ReadingTimeMinutes
);

internal sealed record TocDetectionResult(
    IReadOnlySet<int> PageIndexes,
    IReadOnlyList<string> Titles
);

public sealed record AdminChapterMarker(
    string RawMarker,
    string? PreferredTitle
);

public class PdfService : IPdfService
{
    private const int DefaultReadingTimeMinutes = 15;
    private const int MaxIntroductionLength = 1500;
    private const int TargetChapterWordCount = 900;
    private const int MinChapterWordCount = 280;

    public PdfImportResult ExtractBookContent(byte[] pdfBytes, string fileName)
    {
        if (pdfBytes.Length == 0)
        {
            throw new InvalidOperationException("File PDF không có dữ liệu.");
        }

        using var stream = new MemoryStream(pdfBytes, writable: false);
        using var document = PdfDocument.Open(stream);

        var pageTexts = new List<string>();
        foreach (var page in document.GetPages())
        {
            var pageText = ExtractReadablePageText(page);
            pageText = CleanExtractedText(pageText);
            if (!string.IsNullOrWhiteSpace(pageText))
            {
                pageTexts.Add(pageText);
            }
        }

        var tocDetection = DetectTableOfContents(pageTexts, document.NumberOfPages);
        var contentPages = pageTexts
            .Where((_, index) => !tocDetection.PageIndexes.Contains(index))
            .ToList();

        if (contentPages.Count == 0)
        {
            contentPages = pageTexts;
        }

        var extractedText = CleanExtractedText(string.Join(Environment.NewLine + Environment.NewLine, contentPages));
        if (string.IsNullOrWhiteSpace(extractedText))
        {
            throw new InvalidOperationException("Không trích xuất được nội dung từ file PDF.");
        }

        var chapters = BuildChapters(extractedText, tocDetection.Titles);
        var introduction = BuildIntroduction(extractedText);
        var wordCount = CountWords(extractedText);
        var readingTimeMinutes = Math.Max(DefaultReadingTimeMinutes, (int)Math.Ceiling(wordCount / 220d));

        return new PdfImportResult(
            introduction,
            extractedText,
            chapters,
            readingTimeMinutes,
            document.NumberOfPages);
    }

    public PdfImportResult ExtractBookContent(byte[] pdfBytes, string fileName, string? chapterMarkers)
    {
        if (string.IsNullOrWhiteSpace(chapterMarkers))
        {
            return ExtractBookContent(pdfBytes, fileName);
        }

        if (pdfBytes.Length == 0)
        {
            throw new InvalidOperationException("File PDF không có dữ liệu.");
        }

        using var stream = new MemoryStream(pdfBytes, writable: false);
        using var document = PdfDocument.Open(stream);

        var pageTexts = new List<string>();
        foreach (var page in document.GetPages())
        {
            var pageText = ExtractReadablePageText(page);
            pageText = CleanExtractedText(pageText);
            if (!string.IsNullOrWhiteSpace(pageText))
            {
                pageTexts.Add(pageText);
            }
        }

        var tocDetection = DetectTableOfContents(pageTexts, document.NumberOfPages);
        var contentPages = pageTexts
            .Where((_, index) => !tocDetection.PageIndexes.Contains(index))
            .ToList();

        if (contentPages.Count == 0)
        {
            contentPages = pageTexts;
        }

        var extractedText = CleanExtractedText(string.Join(Environment.NewLine + Environment.NewLine, contentPages));
        if (string.IsNullOrWhiteSpace(extractedText))
        {
            throw new InvalidOperationException("Không trích xuất được nội dung từ file PDF.");
        }

        var adminMarkers = ParseAdminChapterMarkers(chapterMarkers);
        var chapters = BuildChapters(extractedText, tocDetection.Titles, adminMarkers);
        var introduction = BuildIntroduction(extractedText);
        var wordCount = CountWords(extractedText);
        var readingTimeMinutes = Math.Max(DefaultReadingTimeMinutes, (int)Math.Ceiling(wordCount / 220d));

        return new PdfImportResult(
            introduction,
            extractedText,
            chapters,
            readingTimeMinutes,
            document.NumberOfPages);
    }

    private static string ExtractReadablePageText(UglyToad.PdfPig.Content.Page page)
    {
        var words = page.GetWords(NearestNeighbourWordExtractor.Instance)
            .Where(static word => !string.IsNullOrWhiteSpace(word.Text))
            .OrderByDescending(word => word.BoundingBox.Bottom)
            .ThenBy(word => word.BoundingBox.Left)
            .ToList();

        if (words.Count == 0)
        {
            return string.Empty;
        }

        var lineThreshold = CalculateLineThreshold(words);
        var orderedLines = new List<List<UglyToad.PdfPig.Content.Word>>();

        foreach (var word in words)
        {
            var targetLine = orderedLines.FirstOrDefault(line =>
                Math.Abs(GetRepresentativeBottom(line) - word.BoundingBox.Bottom) <= lineThreshold);

            if (targetLine == null)
            {
                targetLine = [];
                orderedLines.Add(targetLine);
            }

            targetLine.Add(word);
        }

        var sb = new StringBuilder();
        double? previousBottom = null;

        foreach (var line in orderedLines.OrderByDescending(GetRepresentativeBottom))
        {
            var lineBottom = GetRepresentativeBottom(line);
            var orderedWords = line
                .OrderBy(word => word.BoundingBox.Left)
                .ToList();

            var lineText = string.Join(" ", orderedWords.Select(word => word.Text.Trim()));
            lineText = NormalizeWordSpacing(lineText);
            if (string.IsNullOrWhiteSpace(lineText))
            {
                continue;
            }

            if (previousBottom.HasValue)
            {
                var gap = previousBottom.Value - lineBottom;
                if (gap > lineThreshold * 2.2)
                {
                    sb.AppendLine();
                }
            }

            sb.AppendLine(lineText);
            previousBottom = lineBottom;
        }

        return sb.ToString();
    }

    private static double CalculateLineThreshold(IReadOnlyList<UglyToad.PdfPig.Content.Word> words)
    {
        var heights = words
            .Select(word => (double)word.BoundingBox.Height)
            .Where(height => height > 0)
            .OrderBy(height => height)
            .ToList();

        if (heights.Count == 0)
        {
            return 4;
        }

        var median = heights[heights.Count / 2];
        return Math.Max(3, median * 0.65);
    }

    private static double GetRepresentativeBottom(IReadOnlyList<UglyToad.PdfPig.Content.Word> line)
    {
        return line.Count == 0 ? 0 : line.Average(word => (double)word.BoundingBox.Bottom);
    }

    private static string NormalizeWordSpacing(string text)
    {
        text = TextSanitizer.FixBrokenVietnamese(text);
        text = Regex.Replace(text, @"\s+", " ", RegexOptions.CultureInvariant).Trim();
        text = Regex.Replace(text, @"\s+([,.;:!?])", "$1", RegexOptions.CultureInvariant);
        return text;
    }

    private static string BuildIntroduction(string extractedText)
    {
        var paragraphs = TextSanitizer.BuildDisplayParagraphs(extractedText)
            .Where(static paragraph => paragraph.Length > 40 && !LooksLikeFrontMatterLine(paragraph))
            .Take(3)
            .ToList();

        var introduction = paragraphs.Count > 0
            ? string.Join(Environment.NewLine + Environment.NewLine, paragraphs)
            : extractedText;

        if (introduction.Length > MaxIntroductionLength)
        {
            introduction = introduction[..MaxIntroductionLength].TrimEnd() + "...";
        }

        return introduction;
    }

    private static IReadOnlyList<PdfChapterDraft> BuildChapters(string extractedText, IReadOnlyList<string> tocTitles)
    {
        return BuildChapters(extractedText, tocTitles, []);
    }

    private static IReadOnlyList<PdfChapterDraft> BuildChapters(
        string extractedText,
        IReadOnlyList<string> tocTitles,
        IReadOnlyList<AdminChapterMarker> adminMarkers)
    {
        var adminMarkedChapters = TryBuildChaptersFromAdminMarkers(extractedText, adminMarkers);
        if (adminMarkedChapters.Count > 0)
        {
            return adminMarkedChapters;
        }

        var tocChapters = TryBuildChaptersFromTocTitles(extractedText, tocTitles);
        if (HasHighConfidenceChapters(tocChapters))
        {
            return tocChapters;
        }

        var headingChapters = TryBuildChaptersFromHeadings(extractedText);
        if (HasHighConfidenceChapters(headingChapters))
        {
            return headingChapters;
        }

        var paragraphChapters = BuildParagraphChunks(extractedText);
        if (paragraphChapters.Count > 0)
        {
            return paragraphChapters;
        }

        return
        [
            new PdfChapterDraft(
                1,
                "Nội dung sách",
                ConvertTextToHtml(extractedText),
                Math.Max(2, (int)Math.Ceiling(CountWords(extractedText) / 220d)))
        ];
    }

    private static IReadOnlyList<AdminChapterMarker> ParseAdminChapterMarkers(string? chapterMarkers)
    {
        if (string.IsNullOrWhiteSpace(chapterMarkers))
        {
            return [];
        }

        var markers = new List<AdminChapterMarker>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        foreach (var rawLine in chapterMarkers.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var normalizedLine = TextSanitizer.FixBrokenVietnamese(rawLine);
            if (string.IsNullOrWhiteSpace(normalizedLine))
            {
                continue;
            }

            var parts = normalizedLine
                .Split('|', 2, StringSplitOptions.TrimEntries)
                .Select(static part => part.Trim())
                .ToArray();

            var marker = parts[0];
            var title = parts.Length > 1 && !string.IsNullOrWhiteSpace(parts[1])
                ? parts[1]
                : null;

            var key = NormalizeForComparison(marker);
            if (key.Length < 3 || !seen.Add(key))
            {
                continue;
            }

            markers.Add(new AdminChapterMarker(marker, title));
        }

        return markers;
    }

    private static IReadOnlyList<PdfChapterDraft> TryBuildChaptersFromAdminMarkers(
        string extractedText,
        IReadOnlyList<AdminChapterMarker> adminMarkers)
    {
        if (adminMarkers.Count == 0)
        {
            return [];
        }

        var lines = GetMeaningfulLines(extractedText);
        if (lines.Count == 0)
        {
            return [];
        }

        var matches = new List<(int LineIndex, AdminChapterMarker Marker)>();
        var cursor = 0;

        foreach (var marker in adminMarkers)
        {
            var lookupCandidates = BuildAdminMarkerLookupCandidates(marker);
            var matched = false;

            for (var i = cursor; i < lines.Count; i++)
            {
                if (LooksLikeTableOfContentsMarkerContext(lines, i))
                {
                    continue;
                }

                if (!lookupCandidates.Any(candidate => IsAdminMarkerMatch(lines, i, candidate)))
                {
                    continue;
                }

                matches.Add((i, marker));
                cursor = i + 1;
                matched = true;
                break;
            }

            if (!matched)
            {
                continue;
            }
        }

        if (matches.Count == 0)
        {
            return [];
        }

        var chapters = new List<PdfChapterDraft>();
        for (var i = 0; i < matches.Count; i++)
        {
            var startIndex = matches[i].LineIndex;
            var endIndex = i < matches.Count - 1 ? matches[i + 1].LineIndex : lines.Count;
            if (endIndex <= startIndex)
            {
                continue;
            }

            var block = string.Join(Environment.NewLine, lines.Skip(startIndex).Take(endIndex - startIndex));
            var chapter = BuildChapterFromAdminMarkerBlock(block, chapters.Count + 1, matches[i].Marker);
            if (chapter != null)
            {
                chapters.Add(chapter);
            }
        }

        return chapters;
    }

    private static bool IsAdminMarkerMatch(IReadOnlyList<string> lines, int lineIndex, string candidate)
    {
        if (lineIndex < 0 || lineIndex >= lines.Count)
        {
            return false;
        }

        if (IsLineMatchForTitle(lines[lineIndex], candidate))
        {
            return true;
        }

        var window = BuildAdminMarkerSearchWindow(lines, lineIndex);
        return IsLooseTitleMatch(window, candidate);
    }

    private static bool LooksLikeTableOfContentsMarkerContext(IReadOnlyList<string> lines, int lineIndex)
    {
        var contextStart = Math.Max(0, lineIndex - 4);
        var contextLength = Math.Min(9, lines.Count - contextStart);
        if (contextLength <= 0)
        {
            return false;
        }

        var contextLines = lines
            .Skip(contextStart)
            .Take(contextLength)
            .ToList();

        var context = string.Join(" ", contextLines);
        var normalizedContext = NormalizeForComparison(context);

        if (normalizedContext.Contains("muc luc", StringComparison.Ordinal) ||
            normalizedContext.Contains("table of contents", StringComparison.Ordinal))
        {
            return true;
        }

        var dotLeaderCount = contextLines.Count(static line => LooksLikeTocEntryLine(line));
        if (dotLeaderCount >= 2)
        {
            return true;
        }

        var neighboringChapterMarkers = contextLines.Count(static line =>
        {
            var normalizedLine = NormalizeForComparison(line);
            return Regex.IsMatch(
                normalizedLine,
                @"^(chuong|chapter|phan|part|section|book|quyen|tap)\s+([0-9ivxlcdm]+|mot|hai|ba|bon|nam|sau|bay|tam|chin|muoi)\b",
                RegexOptions.CultureInvariant);
        });

        return neighboringChapterMarkers >= 3;
    }

    private static IReadOnlyList<string> BuildAdminMarkerLookupCandidates(AdminChapterMarker marker)
    {
        var candidates = new List<string>();

        if (!string.IsNullOrWhiteSpace(marker.PreferredTitle))
        {
            candidates.Add(marker.PreferredTitle);
        }

        if (!string.IsNullOrWhiteSpace(marker.RawMarker))
        {
            candidates.Add(marker.RawMarker);
        }

        return candidates
            .Select(CleanExtractedText)
            .Where(static candidate => !string.IsNullOrWhiteSpace(candidate))
            .Distinct(StringComparer.Ordinal)
            .ToList();
    }

    private static string BuildAdminMarkerSearchWindow(IReadOnlyList<string> lines, int lineIndex)
    {
        var segments = new List<string>();

        for (var offset = 0; offset < 3 && lineIndex + offset < lines.Count; offset++)
        {
            var line = lines[lineIndex + offset];
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            segments.Add(line);

            if (offset == 0 && LooksLikeNarrativeLine(line))
            {
                break;
            }

            if (offset > 0 && LooksLikeNarrativeLine(line) && CountWords(line) > 10)
            {
                break;
            }
        }

        return string.Join(" ", segments);
    }

    private static bool LooksLikeTocEntryLine(string line)
    {
        if (string.IsNullOrWhiteSpace(line))
        {
            return false;
        }

        var cleaned = CleanExtractedText(line);
        if (cleaned.Length < 4)
        {
            return false;
        }

        return Regex.IsMatch(
                   cleaned,
                   @"(?:\.{2,}|…{1,}|\s{2,}|\t+)\s*\d{1,4}\s*$",
                   RegexOptions.CultureInvariant) ||
               Regex.IsMatch(
                   cleaned,
                   @"^(chuong|chapter|phan|part|section|book|quyen|tap).+\s+\d{1,4}$",
                   RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }

    private static bool IsLooseTitleMatch(string source, string candidate)
    {
        var normalizedSource = NormalizeForComparison(source);
        var normalizedCandidate = NormalizeForComparison(candidate);

        if (string.IsNullOrWhiteSpace(normalizedSource) || string.IsNullOrWhiteSpace(normalizedCandidate))
        {
            return false;
        }

        if (normalizedSource.Contains(normalizedCandidate, StringComparison.Ordinal))
        {
            return true;
        }

        var sourceWords = normalizedSource
            .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var candidateWords = normalizedCandidate
            .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (candidateWords.Length == 0)
        {
            return false;
        }

        var matchedWordCount = candidateWords.Count(word =>
            normalizedSource.Contains(word, StringComparison.Ordinal) && word.Length >= 3);

        var requiredMatches = candidateWords.Length switch
        {
            <= 3 => candidateWords.Length,
            <= 6 => candidateWords.Length - 1,
            _ => Math.Max(4, candidateWords.Length - 2)
        };

        if (matchedWordCount < requiredMatches)
        {
            return false;
        }

        var candidateCore = string.Join(" ", candidateWords.Where(static word => word.Length >= 3));
        if (string.IsNullOrWhiteSpace(candidateCore))
        {
            return false;
        }

        return normalizedSource.Contains(candidateCore, StringComparison.Ordinal) ||
               sourceWords.Intersect(candidateWords, StringComparer.Ordinal).Count() >= requiredMatches;
    }

    private static PdfChapterDraft? BuildChapterFromAdminMarkerBlock(
        string block,
        int chapterNumber,
        AdminChapterMarker marker)
    {
        block = CleanExtractedText(block);
        if (string.IsNullOrWhiteSpace(block))
        {
            return null;
        }

        var title = !string.IsNullOrWhiteSpace(marker.PreferredTitle)
            ? CleanTocTitle(marker.PreferredTitle)
            : BuildFallbackTitleFromMarker(marker.RawMarker, chapterNumber);

        var body = RemoveLeadingTitleLine(block, marker.RawMarker);
        if (!string.Equals(marker.RawMarker, title, StringComparison.Ordinal))
        {
            body = RemoveLeadingTitleLine(body, title);
        }

        if (string.IsNullOrWhiteSpace(body))
        {
            body = block;
        }

        if (!HasMeaningfulChapterBody(body, title))
        {
            return null;
        }

        return new PdfChapterDraft(
            chapterNumber,
            title,
            ConvertTextToHtml(body),
            Math.Max(2, (int)Math.Ceiling(CountWords(body) / 220d)));
    }

    private static string BuildFallbackTitleFromMarker(string rawMarker, int chapterNumber)
    {
        var cleaned = CleanExtractedText(rawMarker).Trim().Trim(':', '.', '-', ' ');
        if (!string.IsNullOrWhiteSpace(cleaned))
        {
            return cleaned;
        }

        return $"Chương {chapterNumber}";
    }

    private static bool HasMeaningfulChapterBody(string body, string title)
    {
        var normalizedBody = NormalizeForComparison(body);
        var normalizedTitle = NormalizeForComparison(title);

        if (string.IsNullOrWhiteSpace(normalizedBody))
        {
            return false;
        }

        if (normalizedBody == normalizedTitle)
        {
            return false;
        }

        var bodyWordCount = CountWords(body);
        if (bodyWordCount < 25)
        {
            return false;
        }

        var titleWordCount = Math.Max(1, CountWords(title));
        return bodyWordCount > titleWordCount + 8;
    }

    private static IReadOnlyList<PdfChapterDraft> TryBuildChaptersFromTocTitles(string extractedText, IReadOnlyList<string> tocTitles)
    {
        var filteredTocTitles = FilterTocTitles(tocTitles);
        if (filteredTocTitles.Count == 0)
        {
            return [];
        }

        var lines = GetMeaningfulLines(extractedText);
        if (lines.Count == 0)
        {
            return [];
        }

        var matches = new List<(int LineIndex, string Title)>();
        var cursor = 0;

        foreach (var tocTitle in filteredTocTitles)
        {
            for (var i = cursor; i < lines.Count; i++)
            {
                if (!IsLineMatchForTitle(lines[i], tocTitle))
                {
                    continue;
                }

                matches.Add((i, tocTitle));
                cursor = i + 1;
                break;
            }
        }

        if (matches.Count == 0)
        {
            return [];
        }

        if (filteredTocTitles.Count > 1 && matches.Count < 2)
        {
            return [];
        }

        var chapters = new List<PdfChapterDraft>();
        for (var i = 0; i < matches.Count; i++)
        {
            var startIndex = matches[i].LineIndex;
            var endIndex = i < matches.Count - 1 ? matches[i + 1].LineIndex : lines.Count;
            if (endIndex <= startIndex)
            {
                continue;
            }

            var block = string.Join(Environment.NewLine, lines.Skip(startIndex).Take(endIndex - startIndex));
            var chapter = BuildChapterFromBlock(block, chapters.Count + 1, matches[i].Title);
            if (chapter != null)
            {
                chapters.Add(chapter);
            }
        }

        return chapters;
    }

    private static IReadOnlyList<PdfChapterDraft> TryBuildChaptersFromHeadings(string extractedText)
    {
        var lines = GetMeaningfulLines(extractedText);
        if (lines.Count == 0)
        {
            return [];
        }

        var headingIndexes = FindStructuralHeadingIndexes(lines);
        if (headingIndexes.Count < 2)
        {
            return [];
        }

        var chapters = new List<PdfChapterDraft>();
        for (var i = 0; i < headingIndexes.Count; i++)
        {
            var startIndex = headingIndexes[i];
            var endIndex = i < headingIndexes.Count - 1 ? headingIndexes[i + 1] : lines.Count;
            if (endIndex <= startIndex)
            {
                continue;
            }

            var block = string.Join(Environment.NewLine, lines.Skip(startIndex).Take(endIndex - startIndex));
            var chapter = BuildChapterFromBlock(block, chapters.Count + 1, preferredTitle: null);
            if (chapter != null)
            {
                chapters.Add(chapter);
            }
        }

        return chapters;
    }

    private static IReadOnlyList<PdfChapterDraft> BuildParagraphChunks(string extractedText)
    {
        var paragraphs = TextSanitizer.BuildDisplayParagraphs(extractedText)
            .Where(static paragraph => paragraph.Length > 20 && !LooksLikeFrontMatterLine(paragraph) && !IsStandaloneTableOfContents(paragraph))
            .ToList();

        var sections = new List<string>();
        var builder = new StringBuilder();
        var currentWordCount = 0;

        foreach (var paragraph in paragraphs)
        {
            var paragraphWordCount = CountWords(paragraph);

            if (builder.Length > 0 &&
                currentWordCount >= MinChapterWordCount &&
                currentWordCount + paragraphWordCount > TargetChapterWordCount)
            {
                sections.Add(builder.ToString().Trim());
                builder.Clear();
                currentWordCount = 0;
            }

            if (builder.Length > 0)
            {
                builder.AppendLine();
                builder.AppendLine();
            }

            builder.Append(paragraph);
            currentWordCount += paragraphWordCount;
        }

        if (builder.Length > 0)
        {
            sections.Add(builder.ToString().Trim());
        }

        var chapters = new List<PdfChapterDraft>();
        foreach (var section in sections)
        {
            var chapter = BuildChapterFromBlock(section, chapters.Count + 1, preferredTitle: null);
            if (chapter != null)
            {
                chapters.Add(chapter);
            }
        }

        return chapters;
    }

    private static PdfChapterDraft? BuildChapterFromBlock(string block, int chapterNumber, string? preferredTitle)
    {
        block = CleanExtractedText(block);
        if (string.IsNullOrWhiteSpace(block))
        {
            return null;
        }

        var title = BuildChapterTitle(block, chapterNumber, preferredTitle);
        if (LooksLikeLowQualityChapterTitle(title))
        {
            return null;
        }

        var body = RemoveLeadingTitleLine(block, title);
        if (string.IsNullOrWhiteSpace(body))
        {
            body = block;
        }

        return new PdfChapterDraft(
            chapterNumber,
            title,
            ConvertTextToHtml(body),
            Math.Max(2, (int)Math.Ceiling(CountWords(body) / 220d)));
    }

    private static string BuildChapterTitle(string block, int chapterNumber, string? preferredTitle)
    {
        if (!string.IsNullOrWhiteSpace(preferredTitle) && !LooksLikeLowQualityChapterTitle(preferredTitle))
        {
            return CleanTocTitle(preferredTitle);
        }

        var lines = GetMeaningfulLines(block);
        if (lines.Count == 0)
        {
            return $"Chương {chapterNumber}";
        }

        if (IsPureChapterMarker(lines[0]) && lines.Count > 1)
        {
            var nextLineTitle = SanitizeDisplayTitle(lines[1]);
            if (!LooksLikeLowQualityChapterTitle(nextLineTitle))
            {
                return nextLineTitle;
            }
        }

        foreach (var line in lines.Take(3))
        {
            var cleanedLine = SanitizeDisplayTitle(line);
            if (!LooksLikeLowQualityChapterTitle(cleanedLine))
            {
                return cleanedLine;
            }
        }

        return $"Chương {chapterNumber}";
    }

    private static string RemoveLeadingTitleLine(string block, string title)
    {
        var lines = GetMeaningfulLines(block);
        if (lines.Count == 0)
        {
            return block;
        }

        while (lines.Count > 0 && IsPureChapterMarker(lines[0]))
        {
            lines.RemoveAt(0);
        }

        while (lines.Count > 0 && IsLineMatchForTitle(lines[0], title))
        {
            lines.RemoveAt(0);
        }

        while (lines.Count > 0 && (IsStandaloneTableOfContents(lines[0]) || LooksLikeFrontMatterLine(lines[0])))
        {
            lines.RemoveAt(0);
        }

        while (lines.Count > 0 && IsLineMatchForTitle(lines[0], title))
        {
            lines.RemoveAt(0);
        }

        return string.Join(Environment.NewLine + Environment.NewLine, lines).Trim();
    }

    private static string ConvertTextToHtml(string text)
    {
        var paragraphs = TextSanitizer.BuildDisplayParagraphs(text)
            .Where(static paragraph =>
                paragraph.Length > 0 &&
                !IsStandaloneTableOfContents(paragraph) &&
                !LooksLikeFrontMatterLine(paragraph))
            .ToList();

        if (paragraphs.Count == 0)
        {
            return "<p>Không có nội dung để hiển thị.</p>";
        }

        var htmlParagraphs = paragraphs.Select(static paragraph =>
        {
            var encoded = WebUtility.HtmlEncode(paragraph);
            return $"<p>{encoded}</p>";
        });

        return string.Join(Environment.NewLine, htmlParagraphs);
    }

    private static TocDetectionResult DetectTableOfContents(IReadOnlyList<string> pageTexts, int pageCount)
    {
        var tocPageIndexes = new HashSet<int>();
        var tocTitles = new List<string>();

        for (var pageIndex = 0; pageIndex < pageTexts.Count && pageIndex < 12; pageIndex++)
        {
            var lines = GetMeaningfulLines(pageTexts[pageIndex]);
            if (lines.Count == 0)
            {
                continue;
            }

            var hasTocHeading = lines.Any(static line => IsStandaloneTableOfContents(line));
            var parsedTitles = new List<string>();
            foreach (var line in lines)
            {
                if (TryParseTocTitle(line, pageCount, out var title))
                {
                    parsedTitles.Add(title);
                }
            }

            var looksLikeToc = (hasTocHeading && parsedTitles.Count >= 2) || parsedTitles.Count >= 4;
            if (!looksLikeToc)
            {
                continue;
            }

            tocPageIndexes.Add(pageIndex);
            foreach (var title in parsedTitles)
            {
                if (tocTitles.All(existing =>
                        !string.Equals(NormalizeForComparison(existing), NormalizeForComparison(title), StringComparison.Ordinal)))
                {
                    tocTitles.Add(title);
                }
            }
        }

        return new TocDetectionResult(tocPageIndexes, FilterTocTitles(tocTitles));
    }

    private static bool TryParseTocTitle(string line, int pageCount, out string title)
    {
        title = string.Empty;
        if (IsStandaloneTableOfContents(line) || LooksLikeFrontMatterLine(line))
        {
            return false;
        }

        var candidate = CleanExtractedText(line);
        if (candidate.Length < 4)
        {
            return false;
        }

        var patternWithDotLeaders = Regex.Match(
            candidate,
            @"^(?<title>.+?)(?:\.{2,}|…{1,}|\s{2,}|\t+)\s*(?<page>\d{1,4})$",
            RegexOptions.CultureInvariant);

        if (patternWithDotLeaders.Success && IsReasonablePageNumber(patternWithDotLeaders.Groups["page"].Value, pageCount))
        {
            title = CleanTocTitle(patternWithDotLeaders.Groups["title"].Value);
            return IsValidTocTitle(title);
        }

        var patternWithTrailingNumber = Regex.Match(
            candidate,
            @"^(?<title>.+?)\s+(?<page>\d{1,4})$",
            RegexOptions.CultureInvariant);

        if (patternWithTrailingNumber.Success &&
            IsReasonablePageNumber(patternWithTrailingNumber.Groups["page"].Value, pageCount) &&
            ContainsHeadingSignal(patternWithTrailingNumber.Groups["title"].Value))
        {
            title = CleanTocTitle(patternWithTrailingNumber.Groups["title"].Value);
            return IsValidTocTitle(title);
        }

        return false;
    }

    private static bool IsReasonablePageNumber(string value, int pageCount)
    {
        return int.TryParse(value, out var pageNumber) &&
               pageNumber >= 1 &&
               pageNumber <= Math.Max(pageCount + 20, 999);
    }

    private static bool ContainsHeadingSignal(string value)
    {
        var normalized = NormalizeForComparison(value);
        return Regex.IsMatch(normalized, @"\b(chuong|chapter|phan|part|book|quyen|tap|section|\d+)\b", RegexOptions.CultureInvariant);
    }

    private static bool IsLineMatchForTitle(string line, string title)
    {
        var normalizedLine = NormalizeForComparison(line);
        var normalizedTitle = NormalizeForComparison(title);

        if (normalizedLine == normalizedTitle || normalizedLine.StartsWith(normalizedTitle, StringComparison.Ordinal))
        {
            return true;
        }

        var coreLine = StripHeadingPrefix(normalizedLine);
        var coreTitle = StripHeadingPrefix(normalizedTitle);

        if (!string.IsNullOrWhiteSpace(coreTitle) && coreLine == coreTitle)
        {
            return true;
        }

        return coreTitle.Length >= 5 &&
               (coreLine.Contains(coreTitle, StringComparison.Ordinal) ||
                normalizedLine.Contains(coreTitle, StringComparison.Ordinal));
    }

    private static string StripHeadingPrefix(string value)
    {
        return Regex.Replace(
                value,
                @"^(chuong|chapter|phan|part|book|quyen|tap|section)\s+[\p{L}\p{N}\.\-:]*\s*",
                string.Empty,
                RegexOptions.CultureInvariant)
            .Trim();
    }

    private static bool IsStandaloneTableOfContents(string value)
    {
        var normalized = NormalizeForComparison(value);
        return normalized is "muc luc" or "table of contents" or "noi dung";
    }

    private static IReadOnlyList<string> FilterTocTitles(IEnumerable<string> tocTitles)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var filtered = new List<string>();

        foreach (var rawTitle in tocTitles)
        {
            var title = CleanTocTitle(rawTitle);
            var normalized = NormalizeForComparison(title);

            if (!IsValidTocTitle(title) || !seen.Add(normalized))
            {
                continue;
            }

            filtered.Add(title);
        }

        return filtered;
    }

    private static bool IsValidTocTitle(string title)
    {
        return !string.IsNullOrWhiteSpace(title) &&
               title.Length >= 4 &&
               !LooksLikeFrontMatterLine(title) &&
               !IsPureChapterMarker(title);
    }

    private static string CleanTocTitle(string value)
    {
        value = CleanExtractedText(value);
        value = Regex.Replace(value, @"(?:\.{2,}|…{1,})\s*$", string.Empty, RegexOptions.CultureInvariant);
        value = Regex.Replace(value, @"\s+\d{1,4}$", string.Empty, RegexOptions.CultureInvariant);
        return value.Trim(':', '.', '-', ' ');
    }

    private static string CleanExtractedText(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        value = TextSanitizer.FixBrokenVietnamese(value, trim: false);
        value = Regex.Replace(value, @"\(\s*\*\s*\)", " ", RegexOptions.CultureInvariant);
        value = Regex.Replace(value, @"\r\n|\r", "\n", RegexOptions.CultureInvariant);

        var lines = value
            .Split('\n')
            .Select(CleanLine)
            .Where(static line => !string.IsNullOrWhiteSpace(line))
            .ToList();

        value = string.Join(Environment.NewLine, lines);
        value = Regex.Replace(value, @"[ \t]+", " ", RegexOptions.CultureInvariant);
        value = Regex.Replace(value, @"\n{3,}", Environment.NewLine + Environment.NewLine, RegexOptions.CultureInvariant);
        value = CollapseRepeatedAdjacentPhrases(value);
        return value.Trim();
    }

    private static string CleanLine(string line)
    {
        line = TextSanitizer.FixBrokenVietnamese(WebUtility.HtmlDecode(line), trim: false);
        line = Regex.Replace(line, @"[ \t]+", " ", RegexOptions.CultureInvariant).Trim();
        line = CollapseExactRepeatedSequence(line);
        line = CollapseRepeatedAdjacentPhrases(line);

        if (Regex.IsMatch(line, @"^[\d\s]+$", RegexOptions.CultureInvariant) ||
            Regex.IsMatch(line, @"^[\.\-_\*\u2022\u00B7\s]+$", RegexOptions.CultureInvariant))
        {
            return string.Empty;
        }

        return line;
    }

    private static List<string> GetMeaningfulLines(string value)
    {
        return CleanExtractedText(value)
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(CleanExtractedText)
            .Where(static line => !string.IsNullOrWhiteSpace(line))
            .ToList();
    }

    private static List<int> FindStructuralHeadingIndexes(IReadOnlyList<string> lines)
    {
        var indexes = new List<int>();

        for (var i = 0; i < lines.Count; i++)
        {
            var previousLine = i > 0 ? lines[i - 1] : null;
            var nextLine = i < lines.Count - 1 ? lines[i + 1] : null;

            if (IsStructuralHeading(lines[i], previousLine, nextLine))
            {
                indexes.Add(i);
            }
        }

        return indexes;
    }

    private static bool IsStructuralHeading(string line, string? previousLine, string? nextLine)
    {
        if (LooksLikeFrontMatterLine(line) || IsStandaloneTableOfContents(line))
        {
            return false;
        }

        var normalized = NormalizeForComparison(line);
        if (string.IsNullOrWhiteSpace(normalized))
        {
            return false;
        }

        if (IsPureChapterMarker(normalized))
        {
            return nextLine != null && LooksLikeTitleContinuation(nextLine);
        }

        if (Regex.IsMatch(
                normalized,
                @"^(chuong|chapter|book|quyen|tap)\s+([0-9ivxlcdm]+|mot|hai|ba|bon|nam|sau|bay|tam|chin|muoi)\b",
                RegexOptions.CultureInvariant))
        {
            return !LooksLikeNarrativeLine(line);
        }

        if (Regex.IsMatch(
                normalized,
                @"^(phan|part|section)\s+([0-9ivxlcdm]+|mot|hai|ba|bon|nam|sau|bay|tam|chin|muoi)\b",
                RegexOptions.CultureInvariant))
        {
            return (previousLine == null || !IsPureChapterMarker(previousLine)) && !LooksLikeNarrativeLine(line);
        }

        return false;
    }

    private static string SanitizeDisplayTitle(string value)
    {
        var cleaned = CleanExtractedText(value).Trim().Trim(':', '.', '-', ' ');
        if (string.IsNullOrWhiteSpace(cleaned))
        {
            return string.Empty;
        }

        if (!IsPureChapterMarker(cleaned))
        {
            var separatorIndex = cleaned.IndexOfAny([':', '-', '–']);
            if (separatorIndex > 0)
            {
                var prefix = cleaned[..separatorIndex];
                var suffix = cleaned[(separatorIndex + 1)..].Trim().Trim(':', '.', '-', ' ');
                if (ContainsHeadingSignal(prefix) && !LooksLikeLowQualityChapterTitle(suffix))
                {
                    return suffix;
                }
            }
        }

        return cleaned;
    }

    private static bool IsPureChapterMarker(string value)
    {
        var normalized = NormalizeForComparison(value);
        return Regex.IsMatch(
            normalized,
            @"^(chuong|chapter|book|quyen|tap|phan|part|section)\s+([0-9ivxlcdm]+|mot|hai|ba|bon|nam|sau|bay|tam|chin|muoi)\s*$",
            RegexOptions.CultureInvariant);
    }

    private static bool LooksLikeTitleContinuation(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || LooksLikeFrontMatterLine(value) || IsPureChapterMarker(value))
        {
            return false;
        }

        var trimmed = value.Trim();
        return !LooksLikeNarrativeLine(trimmed) &&
               CountWords(trimmed) <= 14 &&
               trimmed.Length <= 160;
    }

    private static bool HasHighConfidenceChapters(IReadOnlyList<PdfChapterDraft> chapters)
    {
        if (chapters.Count == 0)
        {
            return false;
        }

        if (chapters.Count == 1)
        {
            return !LooksLikeLowQualityChapterTitle(chapters[0].Title) &&
                   CountWords(StripHtml(chapters[0].Content)) >= 120;
        }

        var qualityCount = chapters.Count(chapter => !LooksLikeLowQualityChapterTitle(chapter.Title));
        return qualityCount >= Math.Max(2, (int)Math.Ceiling(chapters.Count * 0.6));
    }

    private static bool LooksLikeLowQualityChapterTitle(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return true;
        }

        var cleaned = CleanExtractedText(value).Trim().Trim(':', '.', '-', ' ');
        if (cleaned.Length < 4 || cleaned.Length > 160)
        {
            return true;
        }

        return IsPureChapterMarker(cleaned) ||
               LooksLikeFrontMatterLine(cleaned) ||
               LooksLikeNarrativeLine(cleaned);
    }

    private static bool LooksLikeNarrativeLine(string value)
    {
        var trimmed = value.Trim();
        if (trimmed.Length == 0)
        {
            return false;
        }

        if (CountWords(trimmed) >= 12 || trimmed.Length > 100)
        {
            return true;
        }

        return trimmed.EndsWith(".", StringComparison.Ordinal) ||
               trimmed.EndsWith(",", StringComparison.Ordinal) ||
               trimmed.EndsWith(";", StringComparison.Ordinal) ||
               trimmed.EndsWith("...", StringComparison.Ordinal) ||
               trimmed.EndsWith("…", StringComparison.Ordinal);
    }

    private static bool LooksLikeFrontMatterLine(string value)
    {
        var normalized = NormalizeForComparison(value);
        if (string.IsNullOrWhiteSpace(normalized))
        {
            return false;
        }

        return normalized is "thong tin ebook"
            or "thong tin sach"
            or "muc luc"
            or "table of contents"
            or "noi dung"
            or "loi noi dau"
            or "loi gioi thieu"
            or "ban quyen"
            or "copyright"
            or "more books at"
            || normalized.StartsWith("thong tin ebook ", StringComparison.Ordinal)
            || normalized.StartsWith("thong tin sach ", StringComparison.Ordinal)
            || normalized.StartsWith("nha xuat ban", StringComparison.Ordinal)
            || normalized.StartsWith("tac gia", StringComparison.Ordinal)
            || normalized.StartsWith("dich gia", StringComparison.Ordinal)
            || normalized.StartsWith("nguoi dich", StringComparison.Ordinal)
            || normalized.StartsWith("more books at", StringComparison.Ordinal);
    }

    private static string CollapseRepeatedAdjacentPhrases(string value)
    {
        return Regex.Replace(
            value,
            @"\b(?<phrase>[\p{L}\p{M}][\p{L}\p{M}\s]{2,40}?)\s*(?<duplicate>\k<phrase>)\b",
            "${phrase}",
            RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
    }

    private static string CollapseExactRepeatedSequence(string line)
    {
        var trimmed = line.Trim();
        if (trimmed.Length < 6)
        {
            return trimmed;
        }

        for (var length = 1; length <= trimmed.Length / 2; length++)
        {
            if (trimmed.Length % length != 0)
            {
                continue;
            }

            var candidate = trimmed[..length];
            if (candidate.Trim().Length < 3)
            {
                continue;
            }

            var repeated = true;
            for (var index = length; index < trimmed.Length; index += length)
            {
                if (!string.Equals(trimmed.Substring(index, length), candidate, StringComparison.Ordinal))
                {
                    repeated = false;
                    break;
                }
            }

            if (repeated)
            {
                return candidate.Trim();
            }
        }

        return trimmed;
    }

    private static string NormalizeForComparison(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var normalized = value.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(normalized.Length);

        foreach (var character in normalized)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(character);
            }
        }

        normalized = builder.ToString()
            .Normalize(NormalizationForm.FormC)
            .ToLowerInvariant()
            .Replace("đ", "d");
        normalized = Regex.Replace(normalized, @"[^\p{L}\p{N}\s]", " ", RegexOptions.CultureInvariant);
        normalized = Regex.Replace(normalized, @"\s+", " ", RegexOptions.CultureInvariant);
        return normalized.Trim();
    }

    private static string StripHtml(string value)
    {
        var text = Regex.Replace(value, "<.*?>", " ");
        return Regex.Replace(text, @"\s+", " ", RegexOptions.CultureInvariant).Trim();
    }

    private static int CountWords(string text)
    {
        return Regex.Matches(text, @"\b[\p{L}\p{M}\p{N}_'-]+\b", RegexOptions.CultureInvariant).Count;
    }
}
