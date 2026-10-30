// Восстанавливает номера и маркеры списков из определений исходного DOCX.
using System.Globalization;
using System.Xml.Linq;

namespace DiplomaGit.Infrastructure.Documents;

internal sealed class ImportedDocxNumbering(XDocument? numbering)
{
    private static readonly (int Value, string Text)[] RomanNumerals =
    [
        (1000, "M"),
        (900, "CM"),
        (500, "D"),
        (400, "CD"),
        (100, "C"),
        (90, "XC"),
        (50, "L"),
        (40, "XL"),
        (10, "X"),
        (9, "IX"),
        (5, "V"),
        (4, "IV"),
        (1, "I")
    ];

    private static readonly XNamespace W = ImportedDocxPackage.Word;
    private readonly Dictionary<string, int[]> counters = [];

    internal string? Next(XElement? properties)
    {
        var id = (string?)properties?.Element(W + "numId")?.Attribute(W + "val");
        if (id is null or "0")
            return null;
        var level = Math.Clamp((int?)properties?.Element(W + "ilvl")?.Attribute(W + "val") ?? 0, 0, 8);
        var instance = numbering?.Root?.Elements(W + "num").FirstOrDefault(item => (string?)item.Attribute(W + "numId") == id);
        var abstractId = (string?)instance?.Element(W + "abstractNumId")?.Attribute(W + "val");
        var definition = numbering?.Root?.Elements(W + "abstractNum").FirstOrDefault(item => (string?)item.Attribute(W + "abstractNumId") == abstractId);
        XElement? Definition(int index) => instance?.Elements(W + "lvlOverride")
            .FirstOrDefault(item => (int?)item.Attribute(W + "ilvl") == index)?.Element(W + "lvl")
            ?? definition?.Elements(W + "lvl").FirstOrDefault(item => (int?)item.Attribute(W + "ilvl") == index);
        var current = Definition(level);
        if (current is null)
            return null;
        var format = (string?)current.Element(W + "numFmt")?.Attribute(W + "val");
        var marker = (string?)current.Element(W + "lvlText")?.Attribute(W + "val") ?? "%1.";
        if (format == "bullet")
            return marker is "\uf0b7" or "\uf06c" ? "•" : marker;
        if (!counters.TryGetValue(id, out var values))
        {
            values = new int[9];
            counters[id] = values;
        }
        var startOverride = instance?.Elements(W + "lvlOverride").FirstOrDefault(item => (int?)item.Attribute(W + "ilvl") == level)?.Element(W + "startOverride");
        var start = (int?)startOverride?.Attribute(W + "val") ?? (int?)current.Element(W + "start")?.Attribute(W + "val") ?? 1;
        values[level] = values[level] == 0 ? start : values[level] + 1;
        Array.Clear(values, level + 1, 8 - level);
        for (var index = 0; index <= level; index++)
        {
            var parent = Definition(index);
            var value = values[index] == 0 ? (int?)parent?.Element(W + "start")?.Attribute(W + "val") ?? 1 : values[index];
            var kind = (string?)parent?.Element(W + "numFmt")?.Attribute(W + "val");
            marker = marker.Replace("%" + (index + 1).ToString(CultureInfo.InvariantCulture), Format(value, kind), StringComparison.Ordinal);
        }
        return marker;
    }

    internal static string Format(int value, string? format)
    {
        if (format is "lowerLetter" or "upperLetter")
        {
            var result = "";
            for (var number = value; number > 0; number = (number - 1) / 26)
                result = (char)('A' + (number - 1) % 26) + result;
            return format == "lowerLetter" ? result.ToLowerInvariant() : result;
        }
        if (format is "lowerRoman" or "upperRoman" && value is > 0 and < 4000)
        {
            var result = "";
            foreach (var (number, text) in RomanNumerals)
            {
                while (value >= number)
                {
                    result += text;
                    value -= number;
                }
            }
            return format == "lowerRoman" ? result.ToLowerInvariant() : result;
        }
        return value.ToString(format == "decimalZero" ? "D2" : null, CultureInfo.InvariantCulture);
    }
}
