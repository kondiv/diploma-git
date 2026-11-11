// Формирует маркеры заголовков и списков до измерения ширины их первой строки.
using System.Globalization;
using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Domain.Documents;

namespace DiplomaGit.Infrastructure.Documents;

internal sealed class DocumentLayoutNumbering
{
    private readonly int[] headings = new int[9];
    private readonly Dictionary<string, int[]> lists = [];
    private string previousList = "";
    private int group;

    public string? Next(DocumentBlock block, DocumentStyleDefinition style)
    {
        var number = WordDocumentFormatting.LayoutHeadingNumber(block, style, headings);
        var definition = WordDocumentFormatting.GetBlockStyle(style, block.Type);
        if (definition.List is not { } list)
        {
            previousList = "";
            return block.DisplayNumber ?? number;
        }

        if (block.ListIncludeParentNumbers is { } includeParents)
            list = list with { IncludeParentNumbers = includeParents };
        var type = block.Type.ToString();
        var key = block.ListId is not null ? type + ":" + block.ListId
            : previousList == type ? type + group : type + ++group;
        if (!lists.TryGetValue(key, out var counters))
        {
            counters = new int[9];
            lists[key] = counters;
        }

        var level = Math.Clamp(block.ListLevel ?? list.Level, 1, 9);
        counters[level - 1] = block.ListStartAt ?? counters[level - 1] + 1;
        Array.Clear(counters, level, 9 - level);
        previousList = type;
        var value = list.IncludeParentNumbers
            ? string.Join(".", counters.Take(level).Select(counter => Format(Math.Max(1, counter), list.NumberFormat)))
            : Format(counters[level - 1], list.NumberFormat);
        var marker = list.Marker;
        for (var index = 1; index <= 9; index++)
        {
            marker = marker.Replace("%" + index, value, StringComparison.Ordinal);
        }

        return block.DisplayNumber ?? marker;
    }

    private static string Format(int number, ListNumberFormat format)
    {
        const string russian = "абвгдежзиклмнопрстуфхцчшщэюя";
        return format switch
        {
            ListNumberFormat.Bullet => "•",
            ListNumberFormat.LowerRussianLetter => russian[(number - 1) % russian.Length].ToString(),
            ListNumberFormat.UpperRussianLetter => russian[(number - 1) % russian.Length].ToString().ToUpperInvariant(),
            ListNumberFormat.LowerLetter => ImportedDocxNumbering.Format(number, "lowerLetter"),
            ListNumberFormat.UpperLetter => ImportedDocxNumbering.Format(number, "upperLetter"),
            ListNumberFormat.LowerRoman => ImportedDocxNumbering.Format(number, "lowerRoman"),
            ListNumberFormat.UpperRoman => ImportedDocxNumbering.Format(number, "upperRoman"),
            ListNumberFormat.DecimalZero => number.ToString("D2", CultureInfo.InvariantCulture),
            _ => number.ToString(CultureInfo.InvariantCulture)
        };
    }
}
