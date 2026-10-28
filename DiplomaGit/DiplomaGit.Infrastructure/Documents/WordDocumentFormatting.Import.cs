// Переносит вычисленное оформление импортированных абзацев и текста в XML Word.
using System.Xml.Linq;
using DiplomaGit.Domain.Documents;

namespace DiplomaGit.Infrastructure.Documents;

internal static partial class WordDocumentFormatting
{
    internal static void RestyleImportedRun(XElement run, ParagraphStyleDefinition style)
    {
        var properties = run.Element(W + "rPr");
        if (properties is null)
        {
            properties = new XElement(W + "rPr");
            run.AddFirst(properties);
        }

        ApplyRun(properties, style);
        NormalizeImportedProperties(properties);
    }

    internal static void ApplyImportedParagraph(XElement paragraph, ParagraphStyleDefinition style)
    {
        var properties = paragraph.Element(W + "pPr");
        if (properties is null)
        {
            properties = new XElement(W + "pPr");
            paragraph.AddFirst(properties);
        }
        ApplyParagraph(properties, style);
        var spacing = properties.Element(W + "spacing")!;
        spacing.SetAttributeValue(W + "line", ToIntegerString(style.LineSpacing.Value
            * (style.LineSpacing.Mode == LineSpacingMode.Multiple ? 240 : 20)));
        spacing.SetAttributeValue(W + "lineRule", style.LineSpacing.Mode switch
        {
            LineSpacingMode.Exact => "exact",
            LineSpacingMode.AtLeast => "atLeast",
            _ => "auto"
        });
        NormalizeImportedProperties(properties);
    }

    internal static void ApplyImportedRun(XElement run, ParagraphStyleDefinition style)
    {
        var properties = new XElement(W + "rPr");
        ApplyRun(properties, style);
        run.AddFirst(properties);
    }

    internal static void NormalizeImportedProperties(XElement properties)
    {
        var temporary = new XDocument(new XElement(properties));
        NormalizeOrder(temporary);
        properties.ReplaceWith(temporary.Root!);
    }
}
