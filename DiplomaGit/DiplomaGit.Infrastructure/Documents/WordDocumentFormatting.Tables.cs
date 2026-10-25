using System.Xml.Linq;
using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Domain.Documents;

namespace DiplomaGit.Infrastructure.Documents;

internal static partial class WordDocumentFormatting
{
    private static XElement WriteTableObject(XElement paragraph, DocumentTable table, DocumentStyleDefinition style)
    {
        var layout = style.BlockStyles.Get(SemanticBlockKind.Table).Table!;
        var columnCount = table.Rows[0].Count;
        var nativeTable = new XElement(W + "tbl",
            CreateTableProperties(layout, table.HeaderRow),
            CreateTableGrid(columnCount));

        for (var rowIndex = 0; rowIndex < table.Rows.Count; rowIndex++)
        {
            var isHeader = rowIndex == 0 && table.HeaderRow;
            var cellKind = isHeader ? SemanticBlockKind.TableHeader : SemanticBlockKind.TableCell;
            var cellStyle = style.BlockStyles.Get(cellKind).Paragraph;
            nativeTable.Add(CreateTableRow(table.Rows[rowIndex], columnCount, cellStyle, layout, isHeader));
        }

        paragraph.ReplaceWith(nativeTable);
        return nativeTable;
    }

    private static XElement CreateTableProperties(TableLayoutDefinition layout, bool hasHeaderRow)
    {
        return new XElement(W + "tblPr",
            new XElement(W + "tblW",
                new XAttribute(W + "w", ToIntegerString(layout.WidthPercent * 50)),
                new XAttribute(W + "type", "pct")),
            CreateTableBorders(layout),
            new XElement(W + "tblLayout",
                new XAttribute(W + "type", layout.WidthMode == TableWidthMode.Fixed ? "fixed" : "autofit")),
            CreateCellMargins(layout.CellPaddingMm),
            new XElement(W + "tblLook", new XAttribute(W + "firstRow", hasHeaderRow ? "1" : "0")));
    }

    private static XElement CreateTableBorders(TableLayoutDefinition layout)
    {
        var borders = new XElement(W + "tblBorders");
        foreach (var edge in new[] { "top", "left", "bottom", "right", "insideH", "insideV" })
        {
            borders.Add(new XElement(W + edge,
                new XAttribute(W + "val", "single"),
                new XAttribute(W + "sz", ToIntegerString(layout.BorderWidthPt * 8)),
                new XAttribute(W + "color", layout.BorderColor.TrimStart('#'))));
        }

        return borders;
    }

    private static XElement CreateCellMargins(decimal paddingMm)
    {
        var margins = new XElement(W + "tblCellMar");
        foreach (var edge in new[] { "top", "left", "bottom", "right" })
        {
            margins.Add(new XElement(W + edge,
                new XAttribute(W + "w", MillimetersToTwips(paddingMm)),
                new XAttribute(W + "type", "dxa")));
        }

        return margins;
    }

    private static XElement CreateTableGrid(int columnCount)
    {
        var columns = Enumerable.Range(0, columnCount)
            .Select(_ => new XElement(W + "gridCol", new XAttribute(W + "w", 9000 / columnCount)));
        return new XElement(W + "tblGrid", columns);
    }

    private static XElement CreateTableRow(IEnumerable<string> cells, int columnCount,
        ParagraphStyleDefinition cellStyle, TableLayoutDefinition layout, bool isHeader)
    {
        var properties = new XElement(W + "trPr");
        if (!layout.AllowRowBreakAcrossPages)
            properties.Add(new XElement(W + "cantSplit"));
        if (isHeader && layout.RepeatHeaderRow)
            properties.Add(new XElement(W + "tblHeader"));

        var nativeCells = cells.Select(text => new XElement(W + "tc",
            new XElement(W + "tcPr",
                new XElement(W + "tcW",
                    new XAttribute(W + "w", 9000 / columnCount),
                    new XAttribute(W + "type", "dxa"))),
            StyledParagraph(text, cellStyle)));

        return new XElement(W + "tr", properties, nativeCells);
    }
}
