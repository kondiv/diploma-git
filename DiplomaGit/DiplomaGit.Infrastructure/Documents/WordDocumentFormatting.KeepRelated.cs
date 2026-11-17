using System.Xml.Linq;
using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Domain.Documents;
using System.Text.RegularExpressions;

namespace DiplomaGit.Infrastructure.Documents;

internal static partial class WordDocumentFormatting
{
    internal static void KeepRelatedContent(XDocument document)
    {
        var body = document.Root?.Element(W + "body");
        if (body is null) return;
        FitTablesToPage(body);
        var elements = body.Elements().Where(element => element.Name != W + "sectPr").ToArray();
        foreach (var paragraph in body.Descendants(W + "p"))
        {
            if (paragraph.Descendants(W + "drawing").Any())
                KeepProperty(EnsureParagraphProperties(paragraph), "keepLines");
        }
        for (var index = 0; index < elements.Length; index++)
        {
            var element = elements[index];
            var text = string.Concat(element.Descendants(W + "t").Select(node => node.Value)).Trim();
            var isTitle = text.ToUpperInvariant() is "СОДЕРЖАНИЕ" or "ОГЛАВЛЕНИЕ";
            var isCaption = Regex.IsMatch(text, @"^(Рисунок|Рис\.|Figure|Fig\.|Таблица|Table)\s*\d", RegexOptions.IgnoreCase);
            if (isTitle && index + 1 < elements.Length)
            {
                KeepPair(element, elements[index + 1]);
            }
            if (isCaption && !element.Descendants(W + "drawing").Any())
            {
                var tableCaption = Regex.IsMatch(text, @"^(Таблица|Table)\s*\d", RegexOptions.IgnoreCase);
                var previousObject = index > 0 && IsObject(elements[index - 1]);
                var nextObject = index + 1 < elements.Length && IsObject(elements[index + 1]);
                // Figure captions below an image must not attach to the next figure.
                if (!tableCaption && previousObject)
                {
                    KeepPair(elements[index - 1], element);
                    var captionProperties = EnsureParagraphProperties(element);
                    KeepProperty(captionProperties, "keepNext");
                    captionProperties.Element(W + "keepNext")!.SetAttributeValue(W + "val", "0");
                }
                else if (nextObject)
                    KeepPair(element, elements[index + 1]);
                else if (previousObject)
                    KeepPair(elements[index - 1], element);
            }
            if (element.Name == W + "sdt" && element.Element(W + "sdtContent") is { } content)
            {
                var tag = (string?)element.Element(W + "sdtPr")?.Element(W + "tag")?.Attribute(W + "val");
                if (tag is "DiplomaGitTableObject" or "DiplomaGitImageObject")
                {
                    var children = content.Elements().ToArray();
                    for (var child = 0; child + 1 < children.Length; child++)
                    {
                        if (children[child].Name == W + "tbl"
                            && children[child + 1].Attribute(Pagination + "tablePart") is not null) continue;
                        KeepPair(children[child], children[child + 1]);
                    }
                }
                else if (element.Descendants(W + "instrText").Any(field => field.Value.TrimStart().StartsWith("TOC ", StringComparison.Ordinal))
                    || element.Descendants(W + "docPartGallery").Any(gallery => (string?)gallery.Attribute(W + "val") == "Table of Contents"))
                {
                    // TOC entries may flow independently. Chaining every entry moves the entire TOC.
                    foreach (var paragraph in content.Elements(W + "p"))
                        Set(EnsureParagraphProperties(paragraph), "keepNext", "0");
                }
            }
        }
    }

    private static void CacheContentsPageNumbers(XDocument document, DocumentLayout layout, PageNumberingDefinition numbering)
    {
        foreach (var field in document.Descendants(W + "fldSimple"))
        {
            var instruction = (string?)field.Attribute(W + "instr") ?? "";
            var match = Regex.Match(instruction, @"PAGEREF\s+_dg_toc_(\d+)");
            if (!match.Success || !int.TryParse(match.Groups[1].Value, out var index)) continue;
            var target = layout.Blocks.FirstOrDefault(block => block.BlockIndex == index);
            var value = field.Descendants(W + "t").FirstOrDefault();
            if (target is not null && value is not null)
            {
                var number = target.PageIndex + numbering.StartAt - numbering.FirstNumberedPage + 1;
                value.Value = Math.Max(1, number).ToString(System.Globalization.CultureInfo.InvariantCulture);
            }
        }
    }

    private static void KeepProperty(XElement properties, string name)
    {
        properties.Element(W + name)?.Remove();
        var value = new XElement(W + name, new XAttribute(W + "val", "1"));
        var previous = name == "keepLines" ? properties.Element(W + "keepNext") : null;
        previous ??= properties.Element(W + "pStyle");
        if (previous is null) properties.AddFirst(value);
        else previous.AddAfterSelf(value);
    }

    private static bool IsObject(XElement element) => element.Name == W + "tbl"
        || element.Descendants(W + "drawing").Any();

    private static void KeepPair(XElement first, XElement second)
    {
        var paragraphs = first.Name == W + "p" ? new[] { first } : first.Descendants(W + "p").ToArray();
        foreach (var paragraph in paragraphs)
        {
            var properties = EnsureParagraphProperties(paragraph);
            KeepProperty(properties, "keepNext");
            KeepProperty(properties, "keepLines");
        }
        var next = second.Name == W + "p" ? second : second.Descendants(W + "p").FirstOrDefault();
        if (next is null) return;
        var nextProperties = EnsureParagraphProperties(next);
        Set(nextProperties, "pageBreakBefore", "0");
        KeepProperty(nextProperties, "keepLines");
        if (second.Name == W + "tbl")
        {
            // Подпись удерживает начало таблицы, а не цепочку всех её страниц.
            foreach (var paragraph in second.Descendants(W + "p"))
            {
                var properties = EnsureParagraphProperties(paragraph);
                properties.Element(W + "keepNext")?.Remove();
                properties.Add(new XElement(W + "keepNext", new XAttribute(W + "val", "0")));
                properties.Element(W + "keepLines")?.Remove();
                properties.Add(new XElement(W + "keepLines", new XAttribute(W + "val", "0")));
            }
            var firstRow = second.Elements(W + "tr").FirstOrDefault();
            var firstRowParagraphs = firstRow?.Descendants(W + "p").ToArray() ?? [];
            for (var index = 0; index + 1 < firstRowParagraphs.Length; index++)
                KeepProperty(EnsureParagraphProperties(firstRowParagraphs[index]), "keepNext");
        }
    }
}
