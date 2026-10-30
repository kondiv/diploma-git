// Записывает таблицы с той же шириной колонок и оформлением ячеек, которые использует серверный расчёт.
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
        var page = style.Layout.Page;
        var pageWidth = page.WidthMm ?? (page.Orientation == PageOrientation.Landscape
            ? (page.Size == PageSize.A3 ? 420m : 297m)
            : (page.Size == PageSize.A3 ? 297m : 210m));
        var bodyWidth = pageWidth - page.MarginLeftMm - page.MarginRightMm - page.GutterMm;
        var tableWidth = (int)Math.Round(bodyWidth * layout.WidthPercent / 100 * 1440m / 25.4m,
            MidpointRounding.AwayFromZero);
        var nativeTable = new XElement(W + "tbl",
            CreateTableProperties(layout, table.HeaderRow),
            CreateTableGrid(columnCount, tableWidth));

        for (var rowIndex = 0; rowIndex < table.Rows.Count; rowIndex++)
        {
            var isHeader = rowIndex == 0 && table.HeaderRow;
            var cellKind = isHeader ? SemanticBlockKind.TableHeader : SemanticBlockKind.TableCell;
            var cellStyle = style.BlockStyles.Get(cellKind).Paragraph;
            var imported = table.CellFormatting is not null && rowIndex < table.CellFormatting.Count
                ? table.CellFormatting[rowIndex] : null;
            nativeTable.Add(CreateTableRow(table.Rows[rowIndex], columnCount, tableWidth,
                cellStyle, imported, layout, isHeader));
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
                new XAttribute(W + "type", "fixed")),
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

    private static XElement CreateTableGrid(int columnCount, int tableWidth)
    {
        var columns = Enumerable.Range(0, columnCount)
            .Select(_ => new XElement(W + "gridCol", new XAttribute(W + "w", tableWidth / columnCount)));
        return new XElement(W + "tblGrid", columns);
    }

    private static XElement CreateTableRow(
        IEnumerable<string> cells,
        int columnCount,
        int tableWidth,
        ParagraphStyleDefinition cellStyle,
        IReadOnlyList<ParagraphStyleDefinition>? cellFormatting,
        TableLayoutDefinition layout,
        bool isHeader)
    {
        var properties = new XElement(W + "trPr");
        if (!layout.AllowRowBreakAcrossPages)
            properties.Add(new XElement(W + "cantSplit"));
        if (isHeader && layout.RepeatHeaderRow)
            properties.Add(new XElement(W + "tblHeader"));

        var nativeCells = cells.Select((text, column) => new XElement(W + "tc",
            new XElement(W + "tcPr",
                new XElement(W + "tcW",
                    new XAttribute(W + "w", tableWidth / columnCount),
                    new XAttribute(W + "type", "dxa"))),
            StyledParagraph(text, cellFormatting is not null && column < cellFormatting.Count
                ? cellFormatting[column] : cellStyle)));

        return new XElement(W + "tr", properties, nativeCells);
    }
}
