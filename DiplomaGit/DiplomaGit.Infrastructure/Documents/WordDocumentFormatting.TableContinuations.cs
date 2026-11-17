using System.Xml.Linq;
using System.Security.Cryptography;
using System.Text;
using DiplomaGit.Application.Contracts.Documents.Models;

namespace DiplomaGit.Infrastructure.Documents;

internal static partial class WordDocumentFormatting
{
    // The editable source remains a single table. Generated export fragments are rejoined on read.
    internal static void RestoreTableContinuations(XDocument document)
    {
        foreach (var first in document.Descendants(W + "tbl").Where(table => table.Attribute(Pagination + "tableId") is not null).ToArray())
        {
            var id = (string)first.Attribute(Pagination + "tableId")!;
            var fragments = document.Descendants().Where(element => (string?)element.Attribute(Pagination + "tablePart") == id).ToArray();
            if ((string?)first.Attribute(Pagination + "sourceTable") is { } snapshot)
            {
                var expected = (string?)first.Attribute(Pagination + "tableDigest");
                if (expected == TableFragmentDigest(new[] { first }.Concat(fragments)))
                {
                    var restored = XElement.Parse(snapshot, LoadOptions.PreserveWhitespace);
                    first.ReplaceWith(restored);
                    foreach (var fragment in fragments) fragment.Remove();
                }
                else
                {
                    // External edits invalidate the snapshot. Preserve the visible edited fragments.
                    first.Attributes().Where(attribute => attribute.Name.Namespace == Pagination).Remove();
                    foreach (var fragment in fragments)
                        fragment.Attributes().Where(attribute => attribute.Name.Namespace == Pagination).Remove();
                }
                continue;
            }
            foreach (var fragment in fragments)
            {
                if (fragment.Name == W + "tbl")
                    first.Add(fragment.Elements(W + "tr").Where(row => row.Attribute(Pagination + "repeated") is null).ToArray());
                fragment.Remove();
            }
            first.Attribute(Pagination + "tableId")!.Remove();
        }
    }

    internal static void MaterializeTableContinuations(XDocument document, DocumentContent content, DocumentLayout layout)
    {
        var body = document.Root?.Element(W + "body");
        if (body is null) return;
        var elements = body.Elements().Where(element => element.Name != W + "sectPr"
            && ReadStyleId(element) != "DiplomaGitTableTail").ToArray();
        foreach (var plan in layout.Blocks.Where(block => block.TableContinuations.Count > 0))
        {
            if (plan.BlockIndex >= elements.Length) continue;
            var element = elements[plan.BlockIndex];
            var table = element.Name == W + "tbl" ? element : element.Descendants(W + "tbl").FirstOrDefault();
            if (table is null) continue;
            var rows = table.Elements(W + "tr").ToArray();
            if (rows.Length != plan.Rows.Count) continue;
            var pages = plan.Rows.SelectMany(row => Enumerable.Range(row.PageIndex, row.EndPageIndex - row.PageIndex + 1))
                .Distinct().Order().ToArray();
            if (pages.Length < 2) continue;
            var sourceSnapshot = new XElement(table).ToString(SaveOptions.DisableFormatting);
            var sourceId = Guid.NewGuid().ToString("N");
            var logicalTable = content.Blocks.ElementAt(plan.BlockIndex).Table!;
            table.SetAttributeValue(Pagination + "tableId", sourceId);
            table.SetAttributeValue(Pagination + "sourceTable", sourceSnapshot);
            var parts = new List<XElement> { table };
            XElement anchor = table;
            var firstPageRows = new List<XElement>();
            foreach (var page in pages)
            {
                var pageRows = new List<XElement>();
                foreach (var row in plan.Rows.Where(row => row.PageIndex <= page && row.EndPageIndex >= page))
                {
                    pageRows.Add(row.PageIndex == row.EndPageIndex ? new XElement(rows[row.RowIndex])
                        : SliceTableRow(rows[row.RowIndex], row, page, logicalTable.Rows[row.RowIndex]));
                }
                if (page == pages[0])
                {
                    firstPageRows = pageRows;
                    continue;
                }
                var continuation = plan.TableContinuations.FirstOrDefault(value => value.PageIndex == page);
                if (continuation is null) continue;
                var caption = StyledParagraph(continuation.Text, continuation.Paragraph);
                caption.SetAttributeValue(Pagination + "tablePart", sourceId);
                var properties = EnsureParagraphProperties(caption);
                Set(properties, "keepNext", "1");
                Set(properties, "pageBreakBefore", "1");
                var fragment = new XElement(W + "tbl", table.Elements().Where(child => child.Name != W + "tr").Select(child => new XElement(child)));
                fragment.SetAttributeValue(Pagination + "tablePart", sourceId);
                if (logicalTable.HeaderRow && plan.Rows[0].EndPageIndex < page)
                {
                    var header = new XElement(rows[0]);
                    header.SetAttributeValue(Pagination + "repeated", "1");
                    fragment.Add(header);
                }
                fragment.Add(pageRows);
                anchor.AddAfterSelf(caption, fragment);
                anchor = fragment;
                parts.Add(caption);
                parts.Add(fragment);
            }
            table.Elements(W + "tr").Remove();
            table.Add(firstPageRows);
            table.SetAttributeValue(Pagination + "tableDigest", TableFragmentDigest(parts));
        }
        if (!document.Descendants(W + "tbl").Any(table => table.Attribute(Pagination + "sourceTable") is not null)) return;
        KeepRelatedContent(document);
        FinalizeTableContinuations(document);
        var root = document.Root!;
        root.SetAttributeValue(XNamespace.Xmlns + "dgPagination", Pagination.NamespaceName);
        XNamespace compatibility = "http://schemas.openxmlformats.org/markup-compatibility/2006";
        var ignored = ((string?)root.Attribute(compatibility + "Ignorable") ?? "")
            .Split(' ', StringSplitOptions.RemoveEmptyEntries).Append("dgPagination").Distinct();
        root.SetAttributeValue(compatibility + "Ignorable", string.Join(" ", ignored));
    }
    internal static void FinalizeTableContinuations(XDocument document)
    {
        // Normalize only generated fragments; untouched source paragraphs keep their original XML.
        var parts = document.Descendants().Where(element => element.Attribute(Pagination + "tableId") is not null
            || element.Attribute(Pagination + "tablePart") is not null).ToArray();
        foreach (var part in parts)
        {
            var temporary = new XDocument(new XElement(part));
            NormalizeOrder(temporary);
            part.ReplaceWith(temporary.Root!);
        }
        foreach (var first in document.Descendants(W + "tbl").Where(table => table.Attribute(Pagination + "sourceTable") is not null))
        {
            var id = (string?)first.Attribute(Pagination + "tableId");
            var fragments = document.Descendants().Where(element => (string?)element.Attribute(Pagination + "tablePart") == id);
            first.SetAttributeValue(Pagination + "tableDigest", TableFragmentDigest(new[] { first }.Concat(fragments)));
        }
    }

    private static XElement SliceTableRow(XElement original, DocumentTableRowLayout layout, int page,
        IReadOnlyList<string> text)
    {
        var result = new XElement(original);
        result.Element(W + "trPr")?.Elements(W + "trHeight").Remove();
        var cells = result.Elements(W + "tc").ToArray();
        for (var column = 0; column < cells.Length; column++)
        {
            var lines = layout.Cells.FirstOrDefault(cell => cell.ColumnIndex == column)?.Lines
                .Where(line => line.PageIndex == page).ToArray() ?? [];
            var start = lines.Length == 0 ? 0 : lines[0].Offset;
            var end = lines.Length == 0 ? 0 : Math.Min(text[column].Length, lines[^1].Offset + lines[^1].Length);
            var position = 0;
            var paragraphs = cells[column].Elements(W + "p").ToArray();
            foreach (var paragraph in paragraphs)
            {
                var length = ReadParagraphText(paragraph).Length;
                var paragraphStart = position;
                position += length + 1; // ReadCellText joins paragraphs with one newline.
                if (paragraphStart + length < start || paragraphStart >= end)
                {
                    paragraph.Remove();
                    continue;
                }
                var offset = paragraphStart;
                var nodes = paragraph.Descendants().Where(node => node.Parent?.Name == W + "r"
                    && (node.Name == W + "t" || node.Name == W + "tab" || node.Name == W + "br" || node.Name == W + "cr")).ToArray();
                foreach (var node in nodes)
                {
                    var nodeLength = node.Name == W + "t" ? node.Value.Length : 1;
                    var from = Math.Clamp(start - offset, 0, nodeLength);
                    var to = Math.Clamp(end - offset, 0, nodeLength);
                    offset += nodeLength;
                    if (to <= from) node.Remove();
                    else if (node.Name == W + "t")
                    {
                        node.Value = node.Value[from..to];
                        node.SetAttributeValue(XNamespace.Xml + "space", "preserve");
                    }
                }
            }
            if (!cells[column].Elements(W + "p").Any())
                cells[column].Add(new XElement(W + "p", paragraphs.FirstOrDefault()?.Element(W + "pPr") is { } properties
                    ? new XElement(properties) : null));
        }
        return result;
    }

    private static string TableFragmentDigest(IEnumerable<XElement> fragments)
    {
        var result = new StringBuilder();
        void Append(XElement element)
        {
            result.Append(element.Name.ToString());
            foreach (var attribute in element.Attributes().Where(attribute => !attribute.IsNamespaceDeclaration
                && attribute.Name != Pagination + "sourceTable" && attribute.Name != Pagination + "tableDigest")
                .OrderBy(attribute => attribute.Name.ToString(), StringComparer.Ordinal))
            {
                result.Append(attribute.Name.ToString());
                result.Append('=');
                result.Append(attribute.Value.Length.ToString(System.Globalization.CultureInfo.InvariantCulture));
                result.Append(':');
                result.Append(attribute.Value);
            }
            result.Append('>');
            foreach (var node in element.Nodes())
            {
                if (node is XElement child) Append(child);
                else if (node is XText text && (!string.IsNullOrWhiteSpace(text.Value) || element.Name == W + "t"))
                    result.Append(text.Value);
            }
            result.Append('/');
        }
        foreach (var fragment in fragments) Append(fragment);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(result.ToString())));
    }

}
