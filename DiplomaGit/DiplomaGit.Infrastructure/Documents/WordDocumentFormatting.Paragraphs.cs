using System.Xml.Linq;
using DiplomaGit.Domain.Documents;

namespace DiplomaGit.Infrastructure.Documents;

internal static partial class WordDocumentFormatting
{
    private static void ApplyParagraph(XElement properties, ParagraphStyleDefinition style)
    {
        Set(properties, "jc", style.Alignment == TextAlignment.Justify ? "both" : ToCamelCase(style.Alignment));
        Toggle(properties, "keepNext", style.KeepWithNext);
        Toggle(properties, "keepLines", style.KeepLinesTogether);
        Toggle(properties, "pageBreakBefore", style.PageBreakBefore);
        Toggle(properties, "widowControl", style.WidowControl);

        ApplyParagraphSpacing(properties, style);
        ApplyParagraphIndentation(properties, style);

        Toggle(properties, "suppressAutoHyphens", style.SuppressHyphenation);
        Toggle(properties, "contextualSpacing", style.Advanced.ContextualSpacing);
        Toggle(properties, "bidi", style.Advanced.RightToLeft);

        if (style.Advanced.ShadingColor is { } shading)
        {
            properties.Add(new XElement(W + "shd",
                new XAttribute(W + "val", "clear"),
                new XAttribute(W + "fill", shading.TrimStart('#'))));
        }

        ApplyParagraphTabs(properties, style.Advanced);
        ApplyParagraphBorders(properties, style.Advanced.Borders);
    }

    private static void ApplyParagraphSpacing(XElement properties, ParagraphStyleDefinition style)
    {
        properties.Element(W + "spacing")?.Remove();
        properties.Add(new XElement(W + "spacing",
            new XAttribute(W + "before", MillimetersToTwips(style.SpaceBeforeMm)),
            new XAttribute(W + "after", MillimetersToTwips(style.SpaceAfterMm)),
            new XAttribute(W + "line", ToIntegerString(GoogleDocsLineSpacing.AutoUnits(style))),
            new XAttribute(W + "lineRule", "auto")));
    }

    private static void ApplyParagraphIndentation(XElement properties, ParagraphStyleDefinition style)
    {
        var firstLineAttribute = style.FirstLineIndentMm < 0 ? "hanging" : "firstLine";
        properties.Element(W + "ind")?.Remove();
        properties.Add(new XElement(W + "ind",
            new XAttribute(W + "left", MillimetersToTwips(style.LeftIndentMm)),
            new XAttribute(W + "right", MillimetersToTwips(style.RightIndentMm)),
            new XAttribute(W + firstLineAttribute, MillimetersToTwips(Math.Abs(style.FirstLineIndentMm)))));
    }

    private static void ApplyParagraphTabs(XElement properties, AdvancedParagraphDefinition settings)
    {
        properties.Element(W + "tabs")?.Remove();
        IEnumerable<XElement> tabs;

        if (settings.Tabs.Count > 0)
        {
            tabs = settings.Tabs.Select(tab => new XElement(W + "tab",
                new XAttribute(W + "val", ToCamelCase(tab.Alignment)),
                new XAttribute(W + "pos", MillimetersToTwips(tab.PositionMm)),
                new XAttribute(W + "leader", ToTabLeaderValue(tab.Leader))));
        }
        else
        {
            var tabCount = (int)(420 / settings.DefaultTabStopMm);
            tabs = Enumerable.Range(1, tabCount).Select(index => new XElement(W + "tab",
                new XAttribute(W + "val", "left"),
                new XAttribute(W + "pos", MillimetersToTwips(settings.DefaultTabStopMm * index))));
        }

        properties.Add(new XElement(W + "tabs", tabs));
    }

    private static void ApplyParagraphBorders(XElement properties, ParagraphBordersDefinition border)
    {
        var borders = new XElement(W + "pBdr");
        var edges = new[]
        {
            ("top", border.Top),
            ("bottom", border.Bottom),
            ("left", border.Left),
            ("right", border.Right),
            ("between", border.Between)
        };

        foreach (var (name, enabled) in edges)
        {
            if (!enabled)
                continue;

            borders.Add(new XElement(W + name,
                new XAttribute(W + "val", ToCamelCase(border.Pattern)),
                new XAttribute(W + "sz", ToIntegerString(border.WidthPt * 8)),
                new XAttribute(W + "space", ToIntegerString(border.DistancePt)),
                new XAttribute(W + "color", border.Color.TrimStart('#'))));
        }

        if (borders.HasElements)
            properties.Add(borders);
    }
}
