using System.Globalization;
using System.Xml.Linq;

namespace DiplomaGit.Infrastructure.Documents;

internal static partial class WordDocumentFormatting
{
    private static double Dimension(XElement? element, string attribute, double fallback = 0) =>
        double.TryParse((string?)element?.Attribute(W + attribute), NumberStyles.Float,
            CultureInfo.InvariantCulture, out var value) ? value : fallback;

    private static void FitTablesToPage(XElement body)
    {
        var finalSection = body.Element(W + "sectPr");
        foreach (var element in body.Elements().Where(element => element.Name != W + "sectPr"))
        {
            var section = element.Descendants(W + "sectPr").FirstOrDefault()
                ?? element.ElementsAfterSelf().SelectMany(next => next.DescendantsAndSelf(W + "sectPr")).FirstOrDefault()
                ?? finalSection;
            var size = section?.Element(W + "pgSz");
            var margins = section?.Element(W + "pgMar");
            var width = Dimension(size, "w", 11906) - Dimension(margins, "left", 1701)
                - Dimension(margins, "right", 567) - Dimension(margins, "gutter");
            var bodyHeight = Dimension(size, "h", 16838) - Dimension(margins, "top", 1134) - Dimension(margins, "bottom", 1134);
            foreach (var drawing in element.Descendants(W + "drawing"))
            {
                var extent = drawing.Descendants().FirstOrDefault(node => node.Name.LocalName == "extent");
                if (!double.TryParse((string?)extent?.Attribute("cx"), out var cx)
                    || !double.TryParse((string?)extent?.Attribute("cy"), out var cy) || cx <= 0 || cy <= 0) continue;
                // Reserve space for a caption as well as the image line box.
                var scale = Math.Min(1, Math.Min(width * 635 / cx, Math.Max(100, bodyHeight - 1361) * 635 / cy));
                if (scale >= 1) continue;
                foreach (var dimension in drawing.Descendants().Where(node => node.Name.LocalName is "extent" or "ext"))
                {
                    if (dimension.Attribute("cx") is not null) dimension.SetAttributeValue("cx", (long)(cx * scale));
                    if (dimension.Attribute("cy") is not null) dimension.SetAttributeValue("cy", (long)(cy * scale));
                }
            }
            foreach (var table in element.DescendantsAndSelf(W + "tbl").Where(table => !table.Ancestors(W + "tbl").Any()).ToArray())
                FitTable(table, Math.Max(100, width));
        }
    }

    private static void FitTable(XElement table, double availableWidth)
    {
        var properties = table.Element(W + "tblPr");
        if (properties is null) { properties = new XElement(W + "tblPr"); table.AddFirst(properties); }
        var indent = Math.Clamp(Dimension(properties.Element(W + "tblInd"), "w"), 0, availableWidth / 2);
        var grid = table.Element(W + "tblGrid")?.Elements(W + "gridCol").ToArray() ?? [];
        var gridWidth = grid.Sum(column => Dimension(column, "w"));
        var declared = properties.Element(W + "tblW");
        var width = (string?)declared?.Attribute(W + "type") == "dxa" ? Dimension(declared, "w") : gridWidth;
        var limit = Math.Floor(availableWidth - indent);
        var target = Math.Min(Math.Max(width, gridWidth), limit);
        if (target <= 0) target = limit;
        if (width > limit || gridWidth > limit)
        {
            declared?.Remove();
            var tableWidth = new XElement(W + "tblW", new XAttribute(W + "w", (int)target), new XAttribute(W + "type", "dxa"));
            var tableStyle = properties.Element(W + "tblStyle");
            if (tableStyle is null) properties.AddFirst(tableWidth); else tableStyle.AddAfterSelf(tableWidth);
            var layout = properties.Element(W + "tblLayout");
            if (layout is null) { layout = new XElement(W + "tblLayout"); properties.Add(layout); }
            layout.SetAttributeValue(W + "type", "fixed");
            if (gridWidth > 0)
                foreach (var column in grid)
                    column.SetAttributeValue(W + "w", Math.Max(1, (int)Math.Floor(Dimension(column, "w") * target / gridWidth)));
        }
        foreach (var row in table.Elements(W + "tr"))
        {
            var columnIndex = 0;
            foreach (var cell in row.Elements(W + "tc"))
            {
                var cellProperties = cell.Element(W + "tcPr");
                var span = Math.Max(1, (int)Dimension(cellProperties?.Element(W + "gridSpan"), "val", 1));
                var cellWidth = grid.Skip(columnIndex).Take(span).Sum(column => Dimension(column, "w"));
                if (cellWidth <= 0) cellWidth = target;
                if (width > limit || gridWidth > limit)
                {
                    cellProperties?.Element(W + "noWrap")?.Remove();
                    var cellSize = cellProperties?.Element(W + "tcW");
                    if (cellSize is not null)
                    {
                        cellSize.SetAttributeValue(W + "w", (int)cellWidth);
                        cellSize.SetAttributeValue(W + "type", "dxa");
                    }
                }
                foreach (var nested in cell.Elements(W + "tbl")) FitTable(nested, Math.Max(100, cellWidth - 216));
                columnIndex += span;
            }
        }
    }
}
