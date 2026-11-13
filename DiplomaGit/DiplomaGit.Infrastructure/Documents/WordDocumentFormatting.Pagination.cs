// Записывает рассчитанные сервером переходы страниц и удерживает небольшие таблицы целиком в DOCX.
using System.Xml.Linq;
using DiplomaGit.Application.Contracts.Documents.Models;

namespace DiplomaGit.Infrastructure.Documents;

internal static partial class WordDocumentFormatting
{
    private static readonly XNamespace Pagination = "urn:diplomagit:pagination:v1";

    private static void ApplyServerPagination(XDocument document, DocumentContent content, DocumentLayout layout)
    {
        var root = document.Root!;
        var prefix = "dgPagination";
        while (root.GetNamespaceOfPrefix(prefix) is { } existing && existing != Pagination)
        {
            prefix += "x";
        }

        root.SetAttributeValue(XNamespace.Xmlns + prefix, Pagination.NamespaceName);
        XNamespace compatibility = "http://schemas.openxmlformats.org/markup-compatibility/2006";
        var ignored = ((string?)root.Attribute(compatibility + "Ignorable") ?? "")
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Append(prefix)
            .Distinct();
        root.SetAttributeValue(compatibility + "Ignorable", string.Join(" ", ignored));

        var elements = root.Element(W + "body")!.Elements()
            .Where(element => element.Name != W + "sectPr" && ReadStyleId(element) != "DiplomaGitTableTail")
            .ToArray();
        var blocks = content.Blocks.ToArray();
        var previousPage = 0;

        foreach (var plan in layout.Blocks)
        {
            var element = elements[plan.BlockIndex];
            var paragraph = element.Name == W + "p" ? element : element.Descendants(W + "p").FirstOrDefault();
            if (plan.PageIndex > previousPage && paragraph is not null && blocks[plan.BlockIndex].PageSetup is null)
            {
                var properties = EnsureParagraphProperties(paragraph);
                var existingBreak = properties.Element(W + "pageBreakBefore");
                var breakValue = (string?)existingBreak?.Attribute(W + "val");
                if (existingBreak is null || breakValue is "0" or "false" or "off")
                {
                    existingBreak?.Remove();
                    properties.Add(new XElement(W + "pageBreakBefore", new XAttribute(Pagination + "generated", "1")));
                }
            }

            if (element.Name == W + "p")
            {
                var breaks = plan.Lines
                    .Where((line, index) => index > 0 && line.PageIndex > plan.Lines[index - 1].PageIndex)
                    .Select(line => line.Offset)
                    .OrderByDescending(offset => offset);
                foreach (var offset in breaks)
                {
                    InsertCalculatedPageBreak(element, offset);
                }
            }

            var table = element.Name == W + "tbl" ? element : element.Descendants(W + "tbl").FirstOrDefault();
            if (table is not null && blocks[plan.BlockIndex].Table is not null)
            {
                KeepCalculatedTableRows(table, plan, layout);
            }

            previousPage = Math.Max(plan.PageIndex, Math.Max(
                plan.Lines.Count == 0 ? 0 : plan.Lines[^1].PageIndex,
                plan.Rows.Count == 0 ? 0 : plan.Rows[^1].EndPageIndex));
            if (blocks[plan.BlockIndex].Type == DocumentBlockType.PageBreak)
            {
                previousPage++;
            }
        }
    }

    private static XElement EnsureParagraphProperties(XElement paragraph)
    {
        var properties = paragraph.Element(W + "pPr");
        if (properties is null)
        {
            properties = new XElement(W + "pPr");
            paragraph.AddFirst(properties);
        }

        return properties;
    }

    private static void InsertCalculatedPageBreak(XElement paragraph, int offset)
    {
        var textNodes = paragraph.Descendants()
            .Where(node => node.Name == W + "t" || node.Name == W + "tab" || node.Name == W + "br")
            .Where(node => node.Parent?.Name == W + "r")
            .Where(node => node.Attribute(Pagination + "generated") is null)
            .Where(text => (string?)text.Parent?.Element(W + "rPr")?.Element(W + "rStyle")?.Attribute(W + "val") != HeadingNumberStyle)
            .ToArray();
        foreach (var text in textNodes)
        {
            var length = text.Name == W + "t" ? text.Value.Length : 1;
            if (offset > length)
            {
                offset -= length;
                continue;
            }

            var run = text.Parent!;
            var breakRun = new XElement(W + "r", new XElement(W + "br",
                new XAttribute(W + "type", "page"), new XAttribute(Pagination + "generated", "1")));
            var tail = new XElement(W + "r");
            if (run.Element(W + "rPr") is { } formatting)
            {
                tail.Add(new XElement(formatting));
            }

            var following = text.ElementsAfterSelf().ToArray();
            if (text.Name == W + "t")
            {
                tail.Add(new XElement(W + "t", new XAttribute(XNamespace.Xml + "space", "preserve"), text.Value[offset..]));
                text.Value = text.Value[..offset];
            }
            else if (offset == 0)
            {
                tail.Add(new XElement(text));
                text.Remove();
            }

            tail.Add(following.Select(node => new XElement(node)));
            following.Remove();
            run.AddAfterSelf(breakRun, tail);
            return;
        }
    }
    private static void KeepCalculatedTableRows(XElement table, DocumentBlockLayout plan, DocumentLayout layout)
    {
        var rows = table.Elements(W + "tr").ToArray();
        var pageHeight = layout.Pages.Count > plan.PageIndex ? layout.Pages[plan.PageIndex].HeightMm : layout.PageHeightMm;
        var bodyHeight = pageHeight - layout.MarginTopMm - layout.MarginBottomMm;
        for (var index = 0; index < rows.Length; index++)
        {
            var properties = rows[index].Element(W + "trPr");
            if (properties is null)
            {
                properties = new XElement(W + "trPr");
                rows[index].AddFirst(properties);
            }

            if (plan.Rows[index].HeightMm <= bodyHeight && properties.Element(W + "cantSplit") is null)
            {
                properties.Add(new XElement(W + "cantSplit"));
            }

            if (!plan.KeepTableTogether)
            {
                foreach (var paragraph in rows[index].Descendants(W + "p"))
                {
                    Set(EnsureParagraphProperties(paragraph), "keepNext", "0");
                    Set(EnsureParagraphProperties(paragraph), "keepLines", "0");
                }
            }
            if (plan.KeepTableTogether && index < rows.Length - 1)
            {
                foreach (var paragraph in rows[index].Descendants(W + "p"))
                {
                    Set(EnsureParagraphProperties(paragraph), "keepNext", "1");
                }
            }
        }
    }
}
