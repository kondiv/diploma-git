using System.Xml.Linq;
using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Domain.Documents;

namespace DiplomaGit.Infrastructure.Documents;

internal static partial class WordDocumentFormatting
{
    private static void WrapCaption(XElement content, DocumentBlock block, DocumentBlock[] blocks, int index,
        DocumentStyleDefinition style, XDocument definitions)
    {
        if (string.IsNullOrWhiteSpace(block.Caption) && string.IsNullOrWhiteSpace(block.CaptionPrefix)) return;
        var kind = block.Type == DocumentBlockType.Table ? SemanticBlockKind.TableCaption : SemanticBlockKind.FigureCaption;
        var definition = style.BlockStyles.Get(kind);
        var settings = definition.Caption!;
        var paragraph = StyledParagraph(block.Caption ?? string.Empty, definition.Paragraph);
        Set(paragraph.Element(W + "pPr")!, "pStyle", "DiplomaGit" + kind);
        var properties = new XElement(W + "rPr");
        ApplyRun(properties, definition.Paragraph);
        Set(properties, "rStyle", "DiplomaGitCaptionNumber");
        var manualPrefix = !string.IsNullOrWhiteSpace(block.CaptionPrefix);
        var prefixProperties = new XElement(properties);
        if (manualPrefix) Set(prefixProperties, "rStyle", "DiplomaGitManualCaptionPrefix");
        paragraph.Element(W + "pPr")!.AddAfterSelf(
            new XElement(W + "r", prefixProperties, TextNodes(manualPrefix
                ? block.CaptionPrefix! : settings.Label + " " + CaptionNumber(blocks, index, settings.Numbering))),
            new XElement(W + "r", new XElement(properties), TextNodes(CaptionSeparator(settings.Separator))));
        if (settings.EndPunctuation.Length > 0)
            paragraph.Add(new XElement(W + "r", new XElement(properties), TextNodes(settings.EndPunctuation)));
        var wrapper = new XElement(W + "sdt", new XElement(W + "sdtPr",
            new XElement(W + "tag", new XAttribute(W + "val", block.Type == DocumentBlockType.Table ? "DiplomaGitTableObject" : "DiplomaGitImageObject"))),
            new XElement(W + "sdtContent", settings.Position == CaptionPosition.Above
                ? new[] { paragraph, new XElement(content) } : new[] { new XElement(content), paragraph }));
        content.ReplaceWith(wrapper);
        foreach (var styleId in new[] { "DiplomaGitCaptionNumber", "DiplomaGitManualCaptionPrefix" })
        if (!definitions.Root!.Elements(W + "style").Any(item => (string?)item.Attribute(W + "styleId") == styleId))
            definitions.Root.Add(new XElement(W + "style", new XAttribute(W + "type", "character"),
                new XAttribute(W + "styleId", styleId), new XElement(W + "name", new XAttribute(W + "val", styleId))));
    }

    internal static string? LayoutCaptionText(DocumentBlock block, DocumentBlock[] blocks, int index, DocumentStyleDefinition style)
    {
        if (block.ImportedImageCaption is { } imported) return imported.Text;
        if (string.IsNullOrWhiteSpace(block.Caption) && string.IsNullOrWhiteSpace(block.CaptionPrefix)) return null;
        var kind = block.Table is not null ? SemanticBlockKind.TableCaption : SemanticBlockKind.FigureCaption;
        var settings = style.BlockStyles.Get(kind).Caption!;
        return (block.CaptionPrefix ?? settings.Label + " " + CaptionNumber(blocks, index, settings.Numbering))
            + CaptionSeparator(settings.Separator) + block.Caption + settings.EndPunctuation;
    }

    private static string CaptionSeparator(string separator) => separator.Trim() is "—" or "–" or "−" or "-" or "•" or ""
        ? " - " : separator;

    private static string CaptionNumber(DocumentBlock[] blocks, int index, CounterDefinition counter)
    {
        var boundary = -1;
        var prefix = string.Empty;
        if (counter.Scope == NumberingScope.WithinSection)
        {
            var headings = blocks.Take(index + 1).Select((block, position) => (block, position))
                .Where(item => item.block.Type == DocumentBlockType.Heading1).ToArray();
            if (headings.Length > 0) { boundary = headings[^1].position; prefix = headings.Length + counter.Separator; }
        }
        else if (counter.Scope == NumberingScope.WithinAppendix)
        {
            boundary = Array.FindLastIndex(blocks, index, index + 1, block => block.Type == DocumentBlockType.AppendixLabel);
            if (boundary >= 0) prefix = blocks[boundary].Text.Trim().Split(' ')[^1] + counter.Separator;
        }
        var number = blocks.Skip(boundary + 1).Take(index - boundary)
            .Count(block => block.Type == blocks[index].Type
                && (!string.IsNullOrWhiteSpace(block.Caption) || !string.IsNullOrWhiteSpace(block.CaptionPrefix)));
        return prefix + (number + counter.StartAt - 1);
    }
}
