using System.Xml.Linq;
using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Domain.Documents;

namespace DiplomaGit.Infrastructure.Documents;

internal static partial class WordDocumentFormatting
{
    private static void WriteParagraphRuns(
        XElement paragraph,
        DocumentBlock block,
        ParagraphStyleDefinition paragraphStyle,
        InlineStylesDefinition inlineStyle,
        XDocument relationships,
        XElement? baseRun,
        int bookmarkId)
    {
        paragraph.Elements().Where(element => element.Name != W + "pPr").Remove();

        if (block.Bookmark is not null)
        {
            paragraph.Add(new XElement(W + "bookmarkStart",
                new XAttribute(W + "id", bookmarkId),
                new XAttribute(W + "name", block.Bookmark)));
        }

        var runs = block.Runs ?? [new DocumentTextRun { Text = block.Text }];
        if (string.Concat(runs.Select(run => run.Text)) != block.Text)
            throw new ArgumentException("Текст runs не совпадает с text.");

        foreach (var run in runs)
        {
            var properties = CreateTextRunProperties(paragraphStyle, baseRun, run.Bold);
            var element = new XElement(W + "r", properties, TextNodes(run.Text));

            if (run.Link is null)
                paragraph.Add(element);
            else
                paragraph.Add(CreateHyperlink(element, properties, run.Link, inlineStyle, relationships));
        }
    }

    private static XElement CreateTextRunProperties(
        ParagraphStyleDefinition paragraphStyle,
        XElement? baseRun,
        bool? manualBold)
    {
        var properties = baseRun is null ? new XElement(W + "rPr") : new XElement(baseRun);
        ApplyRun(properties, paragraphStyle);
        Set(properties, "rStyle", TextRunStyle);

        if (manualBold is { } bold)
        {
            Set(properties, "rStyle", bold ? "DiplomaGitManualBold" : "DiplomaGitManualNotBold");
            Toggle(properties, "b", bold);
            Toggle(properties, "bCs", bold);
        }

        return properties;
    }

    private static XElement CreateHyperlink(
        XElement run,
        XElement properties,
        string link,
        InlineStylesDefinition inlineStyle,
        XDocument relationships)
    {
        if (!IsSafeHyperlink(link))
            throw new ArgumentException("Недопустимая ссылка.");

        Set(properties, "color", inlineStyle.HyperlinkColor.TrimStart('#'));
        Set(properties, "u", inlineStyle.HyperlinkUnderline ? "single" : "none");

        var hyperlink = new XElement(W + "hyperlink", new XAttribute(W + "history", "1"), run);
        if (link.StartsWith('#'))
        {
            hyperlink.SetAttributeValue(W + "anchor", link[1..]);
            return hyperlink;
        }

        var relationshipId = "dgLink" + Guid.NewGuid().ToString("N");
        relationships.Root!.Add(new XElement(Rel + "Relationship",
            new XAttribute("Id", relationshipId),
            new XAttribute("Target", link),
            new XAttribute("TargetMode", "External"),
            new XAttribute("Type", R.NamespaceName + "/hyperlink")));
        hyperlink.SetAttributeValue(R + "id", relationshipId);

        return hyperlink;
    }

    private static void ApplyRun(XElement properties, ParagraphStyleDefinition style)
    {
        var advanced = style.Advanced;
        properties.Element(W + "rFonts")?.Remove();
        properties.Add(new XElement(W + "rFonts", new XAttribute(W + "ascii", style.FontFamily),
            new XAttribute(W + "hAnsi", style.FontFamily), new XAttribute(W + "eastAsia", style.FontFamily), new XAttribute(W + "cs", style.FontFamily)));
        Set(properties, "sz", ToIntegerString(style.FontSizePt * 2));
        Set(properties, "szCs", ToIntegerString(style.FontSizePt * 2));
        Set(properties, "color", style.Color.TrimStart('#'));
        Set(properties, "spacing", ToIntegerString(style.CharacterSpacingPt * 20));
        Toggle(properties, "b", style.Bold);
        Toggle(properties, "bCs", style.Bold);
        Toggle(properties, "i", style.Italic);
        Toggle(properties, "strike", style.StrikeThrough);
        Toggle(properties, "caps", style.TextTransform == TextTransform.Uppercase);
        Toggle(properties, "smallCaps", style.SmallCaps);
        Set(properties, "u", style.Underline ? ToCamelCase(advanced.UnderlinePattern) : "none");
        Set(properties, "w", style.CharacterScalePercent);
        Set(properties, "position", ToIntegerString(advanced.PositionPt * 2));
        Set(properties, "kern", ToIntegerString(advanced.KerningPt * 2));
        Set(properties, "vertAlign", ToCamelCase(advanced.ScriptPosition));
        Toggle(properties, "dstrike", advanced.DoubleStrikeThrough);
        Toggle(properties, "vanish", advanced.Hidden);
        Toggle(properties, "outline", advanced.Outline);
        Toggle(properties, "shadow", advanced.Shadow);
        if (advanced.HighlightColor is { } highlight)
            properties.Add(new XElement(W + "shd", new XAttribute(W + "val", "clear"), new XAttribute(W + "fill", highlight.TrimStart('#'))));
        if (style.Underline)
        {
            Set(properties, "u", ToCamelCase(advanced.UnderlinePattern));
            properties.Element(W + "u")!.SetAttributeValue(W + "color", advanced.UnderlineColor.TrimStart('#'));
        }
    }
}
