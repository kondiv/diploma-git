// Измеряет текст установленными серверными шрифтами, учитывая ручное оформление фрагментов.
using System.Globalization;
using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Domain.Documents;
using SkiaSharp;

namespace DiplomaGit.Infrastructure.Documents;

internal static class DocumentTextMeasurer
{
    private const double PointsToMm = 25.4 / 72;

    private const int MaximumCachedParagraphs = 2048;
    private static readonly ConcurrentDictionary<string, IReadOnlyList<MeasuredDocumentLine>> Measurements = new();
    private static readonly ConcurrentQueue<string> MeasurementOrder = new();

    internal static IReadOnlyList<MeasuredDocumentLine> Lines(
        string text, ParagraphStyleDefinition style, double widthMm,
        IReadOnlyCollection<DocumentTextRun>? runs = null, double firstLineExtraMm = 0)
    {
        var input = JsonSerializer.Serialize(new { text, style, widthMm, runs, firstLineExtraMm });
        var key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(input)));
        if (Measurements.TryGetValue(key, out var cached)) return cached;
        var measured = MeasureLines(text, style, widthMm, runs, firstLineExtraMm);
        if (Measurements.TryAdd(key, measured))
        {
            MeasurementOrder.Enqueue(key);
            while (Measurements.Count > MaximumCachedParagraphs && MeasurementOrder.TryDequeue(out var oldest))
                Measurements.TryRemove(oldest, out _);
        }
        return measured;
    }

    private static List<MeasuredDocumentLine> MeasureLines(
        string text,
        ParagraphStyleDefinition style,
        double widthMm,
        IReadOnlyCollection<DocumentTextRun>? runs = null,
        double firstLineExtraMm = 0)
    {
        var lines = new List<MeasuredDocumentLine>();
        var boundaries = StringInfo.ParseCombiningCharacters(text).Append(text.Length).ToArray();
        var offset = 0;

        do
        {
            var newline = text.IndexOf('\n', offset);
            var paragraphEnd = newline < 0 ? text.Length : newline;
            var available = Math.Max(1, widthMm - (offset == 0
                ? (double)style.FirstLineIndentMm + firstLineExtraMm : 0));
            var low = Array.BinarySearch(boundaries, offset);
            var high = Array.BinarySearch(boundaries, paragraphEnd);
            high = high < 0 ? ~high : high;
            var firstBoundary = low;
            var paragraphBoundary = high;
            var window = 32;
            high = Math.Min(paragraphBoundary, firstBoundary + window);
            while (high < paragraphBoundary
                && Width(text, offset, boundaries[high] - offset, style, runs) <= available)
            {
                window *= 2;
                high = Math.Min(paragraphBoundary, firstBoundary + window);
            }

            while (low < high)
            {
                var middle = (low + high + 1) / 2;
                var width = Width(text, offset, boundaries[middle] - offset, style, runs);
                if (width <= available)
                {
                    low = middle;
                }
                else
                {
                    high = middle - 1;
                }
            }

            var end = boundaries[Math.Min(Math.Max(low, firstBoundary + 1), boundaries.Length - 1)];
            end = Math.Min(end, paragraphEnd);
            if (end < paragraphEnd)
            {
                var wordBoundary = end;
                while (wordBoundary > offset && !char.IsWhiteSpace(text[wordBoundary - 1]))
                {
                    wordBoundary--;
                }

                if (wordBoundary > offset)
                {
                    end = wordBoundary;
                }
            }

            if (end == paragraphEnd && newline >= 0)
            {
                end++;
            }

            var lineHeight = Height(style);
            if (runs is not null)
            {
                var runOffset = 0;
                foreach (var run in runs)
                {
                    if (runOffset < end && runOffset + run.Text.Length > offset)
                    {
                        lineHeight = Math.Max(lineHeight, Height(EffectiveStyle(style, run)));
                    }

                    runOffset += run.Text.Length;
                }
            }

            lines.Add(new MeasuredDocumentLine(offset, end - offset, lineHeight));
            offset = end;
        } while (offset < text.Length);

        if (text.EndsWith('\n'))
        {
            lines.Add(new MeasuredDocumentLine(text.Length, 0, Height(style)));
        }

        return lines;
    }

    internal static double Height(ParagraphStyleDefinition style)
    {
        var ratio = style.FontFamily.Trim().ToLowerInvariant() switch
        {
            "times new roman" or "arial" => 2355d / 2048,
            "calibri" => 2500d / 2048,
            "georgia" => 2327d / 2048,
            "cambria" => 2401d / 2048,
            _ => 1.15
        };
        var size = Math.Round((double)style.FontSizePt * 2, MidpointRounding.AwayFromZero) / 2;
        var natural = size * ratio;
        var interval = (double)GoogleDocsLineSpacing.AutoUnits(style) / 240;

        return natural * interval * PointsToMm;
    }

    internal static string ResolvedFamily(ParagraphStyleDefinition style)
    {
        using var typeface = Typeface(style);
        return typeface.FamilyName;
    }

    internal static double PrefixWidth(string text, ParagraphStyleDefinition style) => Measure(text, style);

    private static double Width(
        string text,
        int start,
        int length,
        ParagraphStyleDefinition style,
        IReadOnlyCollection<DocumentTextRun>? runs)
    {
        if (runs is null || runs.Count == 0)
        {
            return Measure(text.AsSpan(start, length), style);
        }

        var result = 0d;
        var offset = 0;
        foreach (var run in runs)
        {
            var from = Math.Max(start, offset);
            var to = Math.Min(start + length, offset + run.Text.Length);
            if (to > from)
            {
                result += Measure(text.AsSpan(from, to - from), EffectiveStyle(style, run));
            }

            offset += run.Text.Length;
        }

        return result;
    }

    private static ParagraphStyleDefinition EffectiveStyle(ParagraphStyleDefinition baseline, DocumentTextRun run)
    {
        var style = run.Formatting ?? baseline;
        return run.Bold is { } bold ? style with { Bold = bold } : style;
    }

    private static double Measure(ReadOnlySpan<char> text, ParagraphStyleDefinition style)
    {
        using var typeface = Typeface(style);
        using var font = new SKFont(typeface, (float)style.FontSizePt)
        {
            ScaleX = style.CharacterScalePercent / 100f,
            Subpixel = true,
            LinearMetrics = true
        };
        var value = style.TextTransform == TextTransform.Uppercase
            ? text.ToString().ToUpperInvariant() : text.ToString();
        var width = 0d;
        var tabWidth = 12.5 / PointsToMm;
        var pieces = value.Split('\t');
        for (var index = 0; index < pieces.Length; index++)
        {
            if (index > 0)
            {
                width = (Math.Floor(width / tabWidth) + 1) * tabWidth;
            }
            width += font.MeasureText(pieces[index]);
        }
        var extra = Math.Max(0, StringInfo.ParseCombiningCharacters(value).Length - 1)
            * (double)style.CharacterSpacingPt;

        return (width + extra) * PointsToMm;
    }

    private static SKTypeface Typeface(ParagraphStyleDefinition style)
    {
        return SKTypeface.FromFamilyName(style.FontFamily, new SKFontStyle(
            style.Bold ? SKFontStyleWeight.Bold : SKFontStyleWeight.Normal,
            SKFontStyleWidth.Normal,
            style.Italic ? SKFontStyleSlant.Italic : SKFontStyleSlant.Upright));
    }
}
