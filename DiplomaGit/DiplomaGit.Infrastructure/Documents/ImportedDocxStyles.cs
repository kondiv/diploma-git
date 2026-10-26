// Вычисляет оформление абзацев и текста с учётом наследования стилей Word.
using System.Globalization;
using System.Xml.Linq;
using DiplomaGit.Domain.Documents;

namespace DiplomaGit.Infrastructure.Documents;

/// <summary>Объединяет настройки по умолчанию, наследуемые стили и прямое оформление текста.</summary>
internal sealed class ImportedDocxStyles(XDocument? styles, XDocument? theme)
{
    private static readonly XNamespace W = ImportedDocxPackage.Word;
    private static readonly XNamespace A = "http://schemas.openxmlformats.org/drawingml/2006/main";
    private readonly Dictionary<string, XElement> definitions = styles?.Root?.Elements(W + "style")
        .Where(style => style.Attribute(W + "styleId") is not null)
        .GroupBy(style => (string)style.Attribute(W + "styleId")!)
        .ToDictionary(group => group.Key, group => group.First()) ?? [];

    internal ParagraphStyleDefinition Paragraph(XElement paragraph, XElement? run = null)
    {
        var properties = paragraph.Element(W + "pPr");
        var paragraphStyleId = (string?)properties?.Element(W + "pStyle")?.Attribute(W + "val")
            ?? definitions.Values.FirstOrDefault(style => (string?)style.Attribute(W + "type") == "paragraph"
                && style.Attribute(W + "default") is { } isDefault && Enabled(isDefault.Value))?.Attribute(W + "styleId")?.Value;
        var paragraphChain = Chain(paragraphStyleId).ToArray();
        var paragraphProperties = Merge(styles?.Root?.Element(W + "docDefaults")?.Element(W + "pPrDefault")?.Element(W + "pPr"),
            paragraphChain.Select(style => style.Element(W + "pPr")).Append(properties));
        var runProperties = run?.Element(W + "rPr");
        var runStyleId = (string?)runProperties?.Element(W + "rStyle")?.Attribute(W + "val");
        var characterProperties = Merge(styles?.Root?.Element(W + "docDefaults")?.Element(W + "rPrDefault")?.Element(W + "rPr"),
            paragraphChain.Select(style => style.Element(W + "rPr"))
                .Concat(Chain(runStyleId).Select(style => style.Element(W + "rPr")))
                .Append(runProperties));
        return ReadFormatting(paragraphProperties, characterProperties);
    }

    internal int? HeadingLevel(XElement paragraph)
    {
        var id = (string?)paragraph.Element(W + "pPr")?.Element(W + "pStyle")?.Attribute(W + "val");
        var level = paragraph.Element(W + "pPr")?.Element(W + "outlineLvl")
            ?? Chain(id).Reverse().Select(style => style.Element(W + "pPr")?.Element(W + "outlineLvl")).FirstOrDefault(value => value is not null);
        if (int.TryParse(level?.Attribute(W + "val")?.Value, out var value) && value is >= 0 and <= 8)
            return value + 1;
        if (id?.StartsWith("Heading", StringComparison.OrdinalIgnoreCase) == true
            && int.TryParse(id[7..], out var heading) && heading is >= 1 and <= 9)
            return heading;
        return null;
    }

    internal XElement? Numbering(XElement paragraph)
    {
        var id = (string?)paragraph.Element(W + "pPr")?.Element(W + "pStyle")?.Attribute(W + "val");
        return Merge(null, Chain(id).Select(style => style.Element(W + "pPr"))
            .Append(paragraph.Element(W + "pPr"))).Element(W + "numPr");
    }

    private XElement[] Chain(string? id)
    {
        var chain = new List<XElement>();
        var visited = new HashSet<string>();
        while (id is not null && visited.Add(id) && definitions.TryGetValue(id, out var style))
        {
            chain.Add(style);
            id = (string?)style.Element(W + "basedOn")?.Attribute(W + "val");
        }
        chain.Reverse();
        return chain.ToArray();
    }

    private static XElement Merge(XElement? defaults, IEnumerable<XElement?> layers)
    {
        var result = new XElement("properties");
        foreach (var layer in new[] { defaults }.Concat(layers).Where(layer => layer is not null))
        {
            foreach (var property in layer!.Elements())
            {
                var existing = result.Element(property.Name);
                if (existing is not null && property.HasAttributes && !property.HasElements)
                {
                    if (property.Name == W + "ind")
                    {
                        // A direct first-line indent replaces an inherited hanging indent,
                        // including an explicit zero. They are alternative indentation modes.
                        if (property.Attribute(W + "firstLine") is not null)
                        {
                            existing.Attribute(W + "hanging")?.Remove();
                            existing.Attribute(W + "hangingChars")?.Remove();
                        }
                        if (property.Attribute(W + "hanging") is not null)
                        {
                            existing.Attribute(W + "firstLine")?.Remove();
                            existing.Attribute(W + "firstLineChars")?.Remove();
                        }
                    }
                    if (property.Name == W + "rFonts")
                    {
                        foreach (var (direct, themed) in new[] { ("ascii", "asciiTheme"), ("hAnsi", "hAnsiTheme"), ("eastAsia", "eastAsiaTheme"), ("cs", "cstheme") })
                        {
                            if (property.Attribute(W + themed) is not null)
                                existing.Attribute(W + direct)?.Remove();
                            if (property.Attribute(W + direct) is not null)
                                existing.Attribute(W + themed)?.Remove();
                        }
                    }
                    foreach (var attribute in property.Attributes())
                        existing.SetAttributeValue(attribute.Name, attribute.Value);
                }
                else
                {
                    existing?.Remove();
                    result.Add(new XElement(property));
                }
            }
        }
        return result;
    }

    private ParagraphStyleDefinition ReadFormatting(XElement paragraph, XElement run)
    {
        var fonts = run.Element(W + "rFonts");
        var family = (string?)fonts?.Attribute(W + "ascii") ?? (string?)fonts?.Attribute(W + "hAnsi");
        if (family is null)
        {
            var fontTheme = (string?)fonts?.Attribute(W + "asciiTheme") ?? "minorHAnsi";
            var themeFont = fontTheme.StartsWith("major", StringComparison.Ordinal) ? "majorFont" : "minorFont";
            family = (string?)theme?.Descendants(A + themeFont).FirstOrDefault()?.Element(A + "latin")?.Attribute("typeface");
        }
        var spacing = paragraph.Element(W + "spacing");
        var indent = paragraph.Element(W + "ind");
        var hanging = Number(indent, "hanging");
        var color = ResolveColor(run.Element(W + "color"));
        return ParagraphStyleDefinition.Body() with
        {
            FontFamily = string.IsNullOrWhiteSpace(family) ? "Calibri" : family,
            FontSizePt = Number(run.Element(W + "sz"), "val", 22) / 2,
            Color = color,
            Bold = Flag(run, "b"),
            Italic = Flag(run, "i"),
            StrikeThrough = Flag(run, "strike"),
            Underline = run.Element(W + "u") is { } underline && (string?)underline.Attribute(W + "val") != "none",
            SmallCaps = Flag(run, "smallCaps"),
            TextTransform = Flag(run, "caps") ? TextTransform.Uppercase : TextTransform.None,
            CharacterSpacingPt = Number(run.Element(W + "spacing"), "val") / 20,
            CharacterScalePercent = (int)Number(run.Element(W + "w"), "val", 100),
            Alignment = (string?)paragraph.Element(W + "jc")?.Attribute(W + "val") switch
            {
                "center" => TextAlignment.Center,
                "right" or "end" => TextAlignment.Right,
                "both" or "distribute" => TextAlignment.Justify,
                _ => TextAlignment.Left
            },
            LineSpacing = ReadLineSpacing(spacing),
            FirstLineIndentMm = TwipsToMm(hanging != 0 ? -hanging : Number(indent, "firstLine")),
            LeftIndentMm = TwipsToMm(Number(indent, "start", Number(indent, "left"))),
            RightIndentMm = TwipsToMm(Number(indent, "end", Number(indent, "right"))),
            SpaceBeforeMm = TwipsToMm(Number(spacing, "before")),
            SpaceAfterMm = TwipsToMm(Number(spacing, "after")),
            PageBreakBefore = Flag(paragraph, "pageBreakBefore"),
            KeepWithNext = Flag(paragraph, "keepNext"),
            KeepLinesTogether = Flag(paragraph, "keepLines"),
            WidowControl = Flag(paragraph, "widowControl", true),
            SuppressHyphenation = Flag(paragraph, "suppressAutoHyphens")
        };
    }

    private static LineSpacingDefinition ReadLineSpacing(XElement? spacing)
    {
        var line = Number(spacing, "line", 240);
        var rule = (string?)spacing?.Attribute(W + "lineRule");

        if (rule is "exact" or "atLeast")
        {
            return new LineSpacingDefinition
            {
                Mode = rule == "exact" ? LineSpacingMode.Exact : LineSpacingMode.AtLeast,
                Value = line / 20,
                Unit = MeasurementUnit.Point
            };
        }

        return new LineSpacingDefinition
        {
            Value = line / 240
        };
    }

    internal static decimal Number(XElement? element, string attribute, decimal fallback = 0)
    {
        var rawValue = (string?)element?.Attribute(W + attribute);
        var parsed = decimal.TryParse(rawValue, NumberStyles.Number, CultureInfo.InvariantCulture, out var value);

        return parsed ? value : fallback;
    }
    internal static decimal TwipsToMm(decimal value) => decimal.Round(value * 25.4m / 1440, 5);
    private static bool Enabled(string? value) => value is not ("0" or "false" or "off");
    private static bool Flag(XElement parent, string name, bool fallback = false) =>
        parent.Element(W + name) is { } value ? Enabled((string?)value.Attribute(W + "val")) : fallback;

    private string ResolveColor(XElement? properties)
    {
        var color = (string?)properties?.Attribute(W + "val");
        if ((string?)properties?.Attribute(W + "themeColor") is { } themeColor)
        {
            var name = themeColor switch
            {
                "dark1" => "dk1",
                "dark2" => "dk2",
                "light1" => "lt1",
                "light2" => "lt2",
                _ => themeColor
            };
            var definition = theme?.Descendants(A + "clrScheme").FirstOrDefault()?.Element(A + name)?.Elements().FirstOrDefault();
            color = (string?)definition?.Attribute("val") ?? (string?)definition?.Attribute("lastClr") ?? color;
        }
        return color is { Length: 6 } && color.All(Uri.IsHexDigit) ? "#" + color : "#000000";
    }
}
