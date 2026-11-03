// Записывает таблицы с той же шириной колонок и оформлением ячеек, которые использует серверный расчёт.
using System.IO.Compression;
using System.Xml.Linq;
using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Domain.Documents;

namespace DiplomaGit.Infrastructure.Documents;

internal static partial class WordDocumentFormatting
{
    private static XElement WriteTableObject(
        ZipArchive zip,
        XElement paragraph,
        DocumentTable table,
        DocumentStyleDefinition style,
        XDocument relationships,
        decimal? availableWidthMm,
        ref int imageIndex)
    {
        var layout = style.BlockStyles.Get(SemanticBlockKind.Table).Table!;
        var columnCount = table.Rows[0].Count;
        var page = style.Layout.Page;
        var pageWidth = page.WidthMm ?? (page.Orientation == PageOrientation.Landscape
            ? (page.Size == PageSize.A3 ? 420m : 297m)
            : (page.Size == PageSize.A3 ? 297m : 210m));
        var bodyWidth = availableWidthMm
            ?? pageWidth - page.MarginLeftMm - page.MarginRightMm - page.GutterMm;
        var tableWidth = (int)Math.Round(bodyWidth * layout.WidthPercent / 100 * 1440m / 25.4m,
            MidpointRounding.AwayFromZero);
        var nativeTable = new XElement(W + "tbl",
            CreateTableProperties(layout, table.HeaderRow, tableWidth),
            new XElement(W + "tblGrid", Enumerable.Range(0, columnCount).Select(column =>
                new XElement(W + "gridCol", new XAttribute(W + "w",
                    TableColumnWidth(table, column, tableWidth))))));

        for (var rowIndex = 0; rowIndex < table.Rows.Count; rowIndex++)
        {
            var isHeader = rowIndex == 0 && table.HeaderRow;
            var cellKind = isHeader ? SemanticBlockKind.TableHeader : SemanticBlockKind.TableCell;
            var cellStyle = style.BlockStyles.Get(cellKind).Paragraph;
            var imported = table.CellFormatting is not null && rowIndex < table.CellFormatting.Count
                ? table.CellFormatting[rowIndex] : null;
            var contents = table.CellContents is not null && rowIndex < table.CellContents.Count
                ? table.CellContents[rowIndex]
                : null;
            var nativeRow = CreateTableRow(
                zip,
                table.Rows[rowIndex],
                contents,
                table.ColumnWidthsPercent,
                columnCount,
                tableWidth,
                cellStyle,
                imported,
                layout,
                isHeader,
                style,
                relationships,
                ref imageIndex);
            var cells = nativeRow.Elements(W + "tc").ToArray();
            for (var column = 0; column < cells.Length; column++)
            {
                cells[column].Element(W + "tcPr")!.Element(W + "tcW")!
                    .SetAttributeValue(W + "w", TableColumnWidth(table, column, tableWidth));
            }
            if (table.RowHeightsMm is { } heights && heights[rowIndex] > 0)
            {
                nativeRow.Element(W + "trPr")!.Add(new XElement(W + "trHeight",
                    new XAttribute(W + "val", MillimetersToTwips(heights[rowIndex])),
                    new XAttribute(W + "hRule", "atLeast")));
            }
            nativeTable.Add(nativeRow);
        }

        paragraph.ReplaceWith(nativeTable);
        return nativeTable;
    }

    private static int TableColumnWidth(DocumentTable table, int column, int totalWidth) =>
        (int)Math.Round(totalWidth * (table.ColumnWidthsPercent?[column] ?? 100m / table.Rows[0].Count) / 100m);

    private static XElement CreateTableProperties(TableLayoutDefinition layout, bool hasHeaderRow, int tableWidth)
    {
        return new XElement(W + "tblPr",
            new XElement(W + "tblW",
                new XAttribute(W + "w", tableWidth),
                new XAttribute(W + "type", "dxa")),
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
        ZipArchive zip,
        IEnumerable<string> cells,
        IReadOnlyList<DocumentTableCellContent>? contents,
        IReadOnlyList<decimal>? columnWidths,
        int columnCount,
        int tableWidth,
        ParagraphStyleDefinition cellStyle,
        IReadOnlyList<ParagraphStyleDefinition>? cellFormatting,
        TableLayoutDefinition layout,
        bool isHeader,
        DocumentStyleDefinition style,
        XDocument relationships,
        ref int imageIndex)
    {
        var properties = new XElement(W + "trPr");
        if (!layout.AllowRowBreakAcrossPages)
            properties.Add(new XElement(W + "cantSplit"));
        if (isHeader && layout.RepeatHeaderRow)
            properties.Add(new XElement(W + "tblHeader"));

        var cellValues = cells.ToArray();
        var nativeCells = new List<XElement>(cellValues.Length);
        for (var column = 0; column < cellValues.Length; column++)
        {
            var paragraphStyle = cellFormatting is not null && column < cellFormatting.Count
                ? cellFormatting[column]
                : cellStyle;
            var content = contents is not null && column < contents.Count
                ? contents[column]
                : null;
            nativeCells.Add(CreateTableCell(
                zip,
                cellValues[column],
                content,
                (int)Math.Round(tableWidth * (columnWidths?[column] ?? 100m / columnCount) / 100m),
                paragraphStyle,
                style,
                relationships,
                ref imageIndex));
        }

        return new XElement(W + "tr", properties, nativeCells);
    }

    private static XElement CreateTableCell(
        ZipArchive zip,
        string text,
        DocumentTableCellContent? content,
        int width,
        ParagraphStyleDefinition paragraphStyle,
        DocumentStyleDefinition style,
        XDocument relationships,
        ref int imageIndex)
    {
        var cell = new XElement(
            W + "tc",
            new XElement(
                W + "tcPr",
                new XElement(
                    W + "tcW",
                    new XAttribute(W + "w", width),
                    new XAttribute(W + "type", "dxa"))),
            StyledParagraph(text, paragraphStyle));

        if (content is null)
        {
            return cell;
        }

        var layout = style.BlockStyles.Get(SemanticBlockKind.Table).Table!;
        var cellWidthMm = TableCellGeometry.ContentWidthMm(width * 25.4m / 1440m, layout);
        foreach (var image in content.Images)
        {
            var drawing = AddImage(zip, relationships, image, imageIndex++, cellWidthMm);
            var imageParagraph = StyledParagraph(string.Empty, paragraphStyle);
            var properties = imageParagraph.Element(W + "pPr")!;
            properties.Elements(W + "ind").Remove();
            properties.Add(new XElement(W + "ind",
                new XAttribute(W + "left", 0), new XAttribute(W + "right", 0),
                new XAttribute(W + "firstLine", 0)));
            imageParagraph.Elements(W + "r").Remove();
            imageParagraph.Add(new XElement(W + "r", drawing));
            cell.Add(imageParagraph);
        }

        if (content.NestedTable is not null)
        {
            var placeholder = StyledParagraph(string.Empty, paragraphStyle);
            cell.Add(placeholder);
            WriteTableObject(
                zip,
                placeholder,
                content.NestedTable,
                style,
                relationships,
                cellWidthMm,
                ref imageIndex);

            // Word requires a table cell to end with a paragraph after a nested table.
            cell.Add(StyledParagraph(string.Empty, paragraphStyle));
        }

        return cell;
    }
}
