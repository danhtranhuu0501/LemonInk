using System.Globalization;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace ZenRead.Services;

internal static class TextSanitizer
{
    private static readonly Regex ControlCharacterRegex = new(
        @"[\u0000-\u0008\u000B\u000C\u000E-\u001F\u007F\u200B-\u200D\u2060\uFEFF]",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex MultiSpaceRegex = new(
        @"[ \t]+",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex SpaceBeforePunctuationRegex = new(
        @"\s+([,.;:!?%])",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex SuspiciousSequenceRegex = new(
        @"(á»|áº|Ã¡|Ã¢|Ã£|Ã¨|Ã©|Ãª|Ã¬|Ã­|Ã²|Ã³|Ã´|Ãµ|Ã¹|Ãº|Ã½|Ä‘|Æ°|Æ¡|Â·)",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static string FixBrokenVietnamese(string? value, bool trim = true)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var normalized = value;
        for (var i = 0; i < 2; i++)
        {
            var repaired = TryDecodeMojibake(normalized);
            if (string.Equals(repaired, normalized, StringComparison.Ordinal))
            {
                break;
            }

            normalized = repaired;
        }

        normalized = normalized
            .Normalize(NormalizationForm.FormKC)
            .Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace('\r', '\n')
            .Replace('\u00A0', ' ')
            .Replace('\u2028', '\n')
            .Replace('\u2029', '\n');

        normalized = ControlCharacterRegex.Replace(normalized, string.Empty);
        normalized = MultiSpaceRegex.Replace(normalized, " ");
        normalized = SpaceBeforePunctuationRegex.Replace(normalized, "$1");

        return trim ? normalized.Trim() : normalized;
    }

    public static string NormalizeForComparison(string? value)
    {
        var normalized = FixBrokenVietnamese(value);
        if (string.IsNullOrWhiteSpace(normalized))
        {
            return string.Empty;
        }

        normalized = normalized.Normalize(NormalizationForm.FormD);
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
            .Replace("đ", "d", StringComparison.Ordinal);

        normalized = Regex.Replace(normalized, @"[^\p{L}\p{N}\s]", " ", RegexOptions.CultureInvariant);
        normalized = Regex.Replace(normalized, @"\s+", " ", RegexOptions.CultureInvariant);
        return normalized.Trim();
    }

    public static List<string> BuildDisplayParagraphs(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return [];
        }

        var normalized = FixBrokenVietnamese(value, trim: false)
            .Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace('\r', '\n');

        var blocks = Regex.Split(normalized, @"\n\s*\n", RegexOptions.CultureInvariant);
        var paragraphs = new List<string>();

        foreach (var block in blocks)
        {
            var paragraph = JoinWrappedLines(block);
            if (!string.IsNullOrWhiteSpace(paragraph))
            {
                paragraphs.Add(paragraph);
            }
        }

        return paragraphs;
    }

    public static string JoinWrappedLines(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var lines = FixBrokenVietnamese(value, trim: false)
            .Split('\n')
            .Select(NormalizeDisplayLine)
            .Where(static line => !string.IsNullOrWhiteSpace(line))
            .ToList();

        if (lines.Count == 0)
        {
            return string.Empty;
        }

        var builder = new StringBuilder(lines[0]);
        for (var i = 1; i < lines.Count; i++)
        {
            AppendWrappedLine(builder, lines[i]);
        }

        return NormalizeInlineSpacing(builder.ToString());
    }

    public static string ConvertPlainTextToHtml(string? value, string emptyHtml = "<p>Không có nội dung để hiển thị.</p>")
    {
        var paragraphs = BuildDisplayParagraphs(value);
        if (paragraphs.Count == 0)
        {
            return emptyHtml;
        }

        return string.Join(
            Environment.NewLine,
            paragraphs.Select(static paragraph => $"<p>{WebUtility.HtmlEncode(paragraph)}</p>"));
    }

    private static string TryDecodeMojibake(string value)
    {
        if (!LooksLikeMojibake(value))
        {
            return value;
        }

        var candidate = Encoding.UTF8.GetString(Encoding.Latin1.GetBytes(value));
        return IsImproved(value, candidate) ? candidate : value;
    }

    private static bool LooksLikeMojibake(string value)
    {
        return value.IndexOfAny(['Ã', 'Â', 'Ä', 'Å', 'Æ', 'Ð', 'Ñ', 'Ò', 'Ó', 'Ô', 'Õ', 'Ö', 'Ø', 'Ù', 'Ú', 'Û', 'Ü', 'Ý', 'Þ', 'ß', 'â', '�']) >= 0
            || value.Contains("á»", StringComparison.Ordinal)
            || value.Contains("áº", StringComparison.Ordinal)
            || value.Contains("Ã¡", StringComparison.Ordinal)
            || value.Contains("Ä‘", StringComparison.Ordinal)
            || value.Contains("Æ°", StringComparison.Ordinal)
            || value.Contains("Æ¡", StringComparison.Ordinal)
            || value.Contains("Â·", StringComparison.Ordinal);
    }

    private static bool IsImproved(string original, string candidate)
    {
        if (string.IsNullOrWhiteSpace(candidate) || candidate.Contains('\uFFFD'))
        {
            return false;
        }

        return CountSuspiciousCharacters(candidate) < CountSuspiciousCharacters(original);
    }

    private static int CountSuspiciousCharacters(string value)
    {
        var score = 0;

        foreach (var character in value)
        {
            if ("ÃÂÄÅÆÐÑÒÓÔÕÖØÙÚÛÜÝÞßâ�".Contains(character, StringComparison.Ordinal))
            {
                score++;
            }
        }

        score += SuspiciousSequenceRegex.Matches(value).Count * 2;
        return score;
    }

    private static string NormalizeDisplayLine(string line)
    {
        line = WebUtility.HtmlDecode(FixBrokenVietnamese(line, trim: false));
        line = MultiSpaceRegex.Replace(line, " ");
        return line.Trim();
    }

    private static void AppendWrappedLine(StringBuilder builder, string nextLine)
    {
        if (builder.Length == 0)
        {
            builder.Append(nextLine);
            return;
        }

        var previousChar = builder[builder.Length - 1];
        if (previousChar == '-' || previousChar == '/' || IsOpeningPunctuation(previousChar) || StartsWithClosingPunctuation(nextLine))
        {
            builder.Append(nextLine);
            return;
        }

        builder.Append(' ');
        builder.Append(nextLine);
    }

    private static bool IsOpeningPunctuation(char character)
    {
        return character is '(' or '[' or '{' or '“' or '‘' or '"';
    }

    private static bool StartsWithClosingPunctuation(string value)
    {
        return value.Length > 0 && value[0] is ',' or '.' or ';' or ':' or '!' or '?' or ')' or ']' or '}' or '”' or '’' or '"';
    }

    private static string NormalizeInlineSpacing(string value)
    {
        value = MultiSpaceRegex.Replace(value, " ");
        value = SpaceBeforePunctuationRegex.Replace(value, "$1");
        return value.Trim();
    }
}
