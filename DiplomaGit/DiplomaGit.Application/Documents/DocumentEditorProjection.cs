using System.Globalization;
using System.Net;
using System.Text;
using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Domain.Documents;

namespace DiplomaGit.Application.Documents;

/// <summary>Материализует серверную раскладку. Клиент не делит строки и не вычисляет маркеры.</summary>
public static class DocumentEditorProjection
{
    private const double PixelsPerMm = 96d / 25.4;
    private const double PageGap = 24;
    private static string H(string? value) => WebUtility.HtmlEncode(value ?? "");
    private static string N(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);
    private static string Mm(double value) => N(value) + "mm";

    public static string Render(DocumentContent content, DocumentLayout layout, DocumentStyleDefinition? definition = null)
    {
        var html = new StringBuilder();
        var pages = layout.Pages.Count > 0 ? layout.Pages : Enumerable.Repeat(
            new DocumentPageLayout(layout.PageWidthMm, layout.PageHeightMm), layout.PageCount).ToArray();
        var pageTops = new List<double>();
        var height = 0d;
        foreach (var page in pages)
        {
            pageTops.Add(height);
            height += page.HeightMm * PixelsPerMm + PageGap;
        }
        double Y(int page, double top) => pageTops[Math.Clamp(page, 0, pageTops.Count - 1)] + top * PixelsPerMm;
        var width = pages.Max(page => page.WidthMm);
        html.Append(CultureInfo.InvariantCulture, $"<div class='server-document' style='position:relative;width:{Mm(width)};height:{N(height)}px'>");
        for (var page = 0; page < pages.Count; page++)
        {
            html.Append(CultureInfo.InvariantCulture, $"<!--editor-fragment:page:{page}-->");
            html.Append(CultureInfo.InvariantCulture,
                $"<div aria-label='Страница {page + 1}' style='position:absolute;left:0;top:{N(pageTops[page])}px;width:{Mm(pages[page].WidthMm)};"
                + $"height:{Mm(pages[page].HeightMm)};background:white;border-inline:1px solid #d3d6db;pointer-events:none'>");
            RunningContent(html, page + 1, definition ?? DocumentStyleDefinition.Gost7322017());
            html.Append("</div><!--/editor-fragment-->");
        }
        var blocks = content.Blocks.ToArray();
        foreach (var item in layout.Blocks)
        {
            var block = blocks[item.BlockIndex];
            var fragmentKey = block.BlockId?.ToString() ?? "index-" + item.BlockIndex.ToString(CultureInfo.InvariantCulture);
            html.Append(CultureInfo.InvariantCulture, $"<!--editor-fragment:block:{fragmentKey}-->");
            var paragraph = item.Paragraph ?? ParagraphStyleDefinition.Body();
            var top = Y(item.PageIndex, item.TopMm);
            var left = layout.MarginLeftMm + (double)paragraph.LeftIndentMm;
            var style = $"position:absolute;left:{Mm(left)};top:{N(top)}px;width:{Mm(item.WidthMm)};{Font(paragraph)}";
            if (block.Table is null && block.Image is null && block.Type is not (DocumentBlockType.TableOfContents or DocumentBlockType.PageBreak))
            {
                var last = (item.Lines.Count == 0 ? null : item.Lines[^1]);
                var boxHeight = last is null ? item.HeightMm * PixelsPerMm : Y(last.PageIndex, last.TopMm + last.HeightMm) - top;
                html.Append(CultureInfo.InvariantCulture,
                    $"<div id='block-{block.BlockId}' role='textbox' aria-label='Текст документа' data-document-text data-readonly='{block.IsReadOnly.ToString().ToLowerInvariant()}' "
                    + $"contenteditable='{(!block.IsReadOnly).ToString().ToLowerInvariant()}' spellcheck='true' style='{H(style)}height:{N(Math.Max(boxHeight, 16))}px'>");
                foreach (var line in item.Lines)
                {
                    var isFirst = line.Offset == 0;
                    var indent = isFirst ? (double)paragraph.FirstLineIndentMm : 0;
                    html.Append(CultureInfo.InvariantCulture,
                        $"<span data-line {(isFirst && item.Marker is not null ? "data-marker=\"" + H(item.Marker + " ") + "\"" : "")} "
                        + $"data-offset='{line.Offset}' style='position:absolute;display:block;white-space:pre;top:{N(Y(line.PageIndex, line.TopMm) - top)}px;"
                        + $"left:0;width:100%;height:{Mm(line.HeightMm)};line-height:{Mm(line.HeightMm)};text-indent:{Mm(indent)};"
                        + $"text-align:{paragraph.Alignment.ToString().ToLowerInvariant()};text-align-last:{(paragraph.Alignment == TextAlignment.Justify && line != item.Lines[^1] ? "justify" : "auto")}'>");
                    Runs(html, DocumentEditEngine.SliceRuns(block, line.Offset, Math.Min(block.Text.Length, line.Offset + line.Length)));
                    if (line.Length == 0) html.Append("<br>");
                    html.Append("</span>");
                }
                html.Append("</div>");

            }
            else
            {
                html.Append(CultureInfo.InvariantCulture, $"<section id='block-{block.BlockId}' tabindex='0' data-document-object='{block.Type}' style='{H(style)}'>");
                var caption = item.CaptionText;
                var captionAbove = item.CaptionAbove;
                var captionTop = captionAbove ? 0 : item.HeightMm - item.CaptionHeightMm;
                Caption(html, caption, item.CaptionParagraph, captionTop, item.CaptionHeightMm);
                if (block.Image is { } image)
                {
                    html.Append(CultureInfo.InvariantCulture,
                        $"<img alt='{H(image.AltText)}' src='data:{H(image.ContentType)};base64,{H(image.DataBase64)}' style='position:absolute;"
                        + $"top:{Mm(captionAbove ? item.CaptionHeightMm : 0)};display:block;width:{Mm(item.ObjectWidthMm)};height:{Mm(item.ObjectHeightMm)};"
                        + $"max-width:100%;margin:auto' data-select-object>");
                }
                if (block.Table is { } table)
                    TableLayout(html, table, block.BlockId, block.IsReadOnly, item, top, Y);
                if (block.Type == DocumentBlockType.TableOfContents)
                {
                    var entries = block.ImportedContents;
                    if (entries is not null)
                    {
                        var imported = entries.ToArray();
                        foreach (var entryLayout in item.ContentsEntries)
                        {
                            var entry = imported[entryLayout.EntryIndex];
                            foreach (var line in entryLayout.Lines)
                            {
                                var lastLine = line == entryLayout.Lines[^1];
                                html.Append(CultureInfo.InvariantCulture,
                                    $"<div style='position:absolute;top:{N(Y(line.PageIndex, line.TopMm) - top)}px;"
                                    + $"left:{Mm((double)entry.Formatting.LeftIndentMm)};right:{Mm((double)entry.Formatting.RightIndentMm)};"
                                    + $"height:{Mm(line.HeightMm)};line-height:{Mm(line.HeightMm)};display:flex;{H(Font(entry.Formatting))}'>");
                                html.Append("<span>");
                                Runs(html, DocumentEditEngine.SliceRuns(new DocumentBlock
                                {
                                    Type = DocumentBlockType.Paragraph, Text = entry.Text, Runs = entry.Runs
                                }, line.Offset, Math.Min(entry.Text.Length, line.Offset + line.Length)));
                                html.Append("</span>");
                                if (lastLine)
                                {
                                    html.Append(CultureInfo.InvariantCulture, $"<span style='flex:1;{(entry.DottedLeader ? "border-bottom:1px dotted;" : "")}margin:0 2mm 1.5mm'></span>");
                                    html.Append(CultureInfo.InvariantCulture, $"<span>{H(entry.PageNumber)}</span>");
                                }
                                html.Append("</div>");
                            }
                        }
                    }
                    else
                        foreach (var heading in blocks.Where(value => value.Type.ToString().StartsWith("Heading", StringComparison.Ordinal)
                            || value.Type == DocumentBlockType.StructuralHeading))
                        {
                            var headingIndex = Array.IndexOf(blocks, heading);
                            var position = layout.Blocks.FirstOrDefault(value => value.BlockIndex == headingIndex);
                            ContentsEntry(html, heading.Text, position is null ? "" : (position.PageIndex + 1).ToString(CultureInfo.InvariantCulture));
                        }
                }
                if (block.Type == DocumentBlockType.PageBreak)
                    html.Append("<span aria-label='Разрыв страницы' hidden></span>");
                
                if (!block.IsReadOnly)
                {
                    html.Append("<div data-object-controls hidden>");
                    html.Append(CultureInfo.InvariantCulture, $"<button type='button' data-edit-action='Remove' data-block-id='{block.BlockId}'>Удалить</button>");
                    if (block.Table is not null)
                    {
                        TableControls(html, block.BlockId, "");
                    }
                    if (block.Image is not null)
                        html.Append(CultureInfo.InvariantCulture,
                            $"<label>Ширина, мм <input data-edit-field='ResizeImage' data-block-id='{block.BlockId}' type='number' "
                            + $"min='1' max='500' value='{N((double)block.Image.WidthMm)}'></label>");
                    if (block.Image is not null)
                        html.Append(CultureInfo.InvariantCulture,
                            $"<label>Описание изображения <input data-edit-field='SetImageAlt' data-block-id='{block.BlockId}' value='{H(block.Image.AltText)}'></label>");
                    html.Append(CultureInfo.InvariantCulture,
                            $"<label>Подпись <input data-edit-field='SetCaption' data-block-id='{block.BlockId}' value='{H(block.Caption)}'></label>");
                    html.Append("</div>");
                }
                html.Append("</section>");
            }
            html.Append("<!--/editor-fragment-->");
        }
        if (blocks.Length == 0)
        {
            html.Append("<!--editor-fragment:block:empty-->");
            html.Append(CultureInfo.InvariantCulture,
                $"<div id='block-empty' role='textbox' aria-label='Текст документа' data-document-text contenteditable='true' "
                + $"style='position:absolute;left:{Mm(layout.MarginLeftMm)};top:{Mm(layout.MarginTopMm)};width:150mm;"
                + $"min-height:8mm'><br></div>");
            html.Append("<!--/editor-fragment-->");
        }
        return html.Append("</div>").ToString();
    }

    private static void RunningContent(StringBuilder html, int physicalPage, DocumentStyleDefinition definition)
    {
        var numbering = definition.Layout.PageNumbering;
        var running = definition.Layout.HeaderFooter;
        var first = physicalPage == 1 && running.DifferentFirstPage;
        var even = physicalPage % 2 == 0 && running.DifferentOddAndEvenPages;
        var header = first ? running.FirstPageHeader : even ? running.EvenPageHeader : running.Header;
        var footer = first ? running.FirstPageFooter : even ? running.EvenPageFooter : running.Footer;
        if (header?.Enabled == true)
            html.Append(CultureInfo.InvariantCulture,
                $"<div style='position:absolute;left:0;width:100%;top:{Mm((double)running.HeaderDistanceMm)};"
                + $"text-align:{header.Alignment.ToString().ToLowerInvariant()};{H(Font(header.Paragraph))}'>{H(header.Text)}</div>");
        if (footer?.Enabled == true)
            html.Append(CultureInfo.InvariantCulture,
                $"<div style='position:absolute;left:0;width:100%;bottom:{Mm((double)running.FooterDistanceMm)};"
                + $"text-align:{footer.Alignment.ToString().ToLowerInvariant()};{H(Font(footer.Paragraph))}'>{H(footer.Text)}</div>");
        if (!numbering.Enabled || physicalPage < numbering.FirstNumberedPage || physicalPage == 1 && !numbering.ShowOnFirstPage)
            return;
        var value = physicalPage - numbering.FirstNumberedPage + numbering.StartAt;
        var position = numbering.Position.ToString();
        var edge = position.StartsWith("Top", StringComparison.Ordinal) ? "top" : "bottom";
        var alignment = position.EndsWith("Left", StringComparison.Ordinal) ? "left"
            : position.EndsWith("Right", StringComparison.Ordinal) ? "right" : "center";
        var number = PageNumber(value, numbering.Format);
        html.Append(CultureInfo.InvariantCulture,
            $"<span style='position:absolute;{edge}:8mm;left:0;width:100%;text-align:{alignment};font:10pt Arial'>"
            + $"{H(numbering.Prefix + number + numbering.Suffix)}</span>");
    }

    private static string PageNumber(int value, PageNumberFormat format)
    {
        if (format is PageNumberFormat.UpperLetter or PageNumberFormat.LowerLetter)
        {
            var letters = "";
            for (var current = value; current > 0; current = (current - 1) / 26)
                letters = (char)('A' + (current - 1) % 26) + letters;
            return format == PageNumberFormat.LowerLetter ? letters.ToLowerInvariant() : letters;
        }
        if (format is PageNumberFormat.UpperRoman or PageNumberFormat.LowerRoman)
        {
            var remaining = value;
            var roman = new StringBuilder();
            foreach (var (amount, glyph) in new (int, string)[]
            {
                (1000, "M"), (900, "CM"), (500, "D"), (400, "CD"), (100, "C"), (90, "XC"),
                (50, "L"), (40, "XL"), (10, "X"), (9, "IX"), (5, "V"), (4, "IV"), (1, "I")
            })
            {
                while (remaining >= amount) { roman.Append(glyph); remaining -= amount; }
            }
            return format == PageNumberFormat.LowerRoman ? roman.ToString().ToLowerInvariant() : roman.ToString();
        }
        return value.ToString(CultureInfo.InvariantCulture);
    }

    private static void ContentsEntry(StringBuilder html, string text, string? page) =>
        html.Append(CultureInfo.InvariantCulture,
            $"<div style='display:flex;line-height:1.5'><span>{H(text)}</span><span style='flex:1;border-bottom:1px "
            + $"dotted;margin:0 2mm 1.5mm'></span><span>{H(page)}</span></div>");
    private static void Caption(StringBuilder html, string? text, ParagraphStyleDefinition? paragraph, double top, double height)
    {
        html.Append(CultureInfo.InvariantCulture,
            $"<div style='position:absolute;top:{Mm(top)};height:{Mm(height)};width:100%;text-align:{(paragraph?.Alignment ?? TextAlignment.Center).ToString().ToLowerInvariant()};{H(Font(paragraph ?? ParagraphStyleDefinition.Body()))}'>{H(text)}</div>");
    }
    private static void TableControls(StringBuilder html, Guid? blockId, string path)
    {
        foreach (var (action, label) in new (string, string)[]
        {
            ("AddTableRow", "Добавить строку"), ("RemoveTableRow", "Убрать последнюю строку"),
            ("AddTableColumn", "Добавить столбец"), ("RemoveTableColumn", "Убрать последний столбец"),
            ("ToggleTableHeader", "Переключить строку заголовка")
        })
        {
            html.Append(CultureInfo.InvariantCulture,
                $"<button type='button' data-edit-action='{action}' data-block-id='{blockId}' "
                + $"data-table-path='{H(path)}'>{label}</button>");
        }
    }

    private static void TableLayout(StringBuilder html, DocumentTable table, Guid? blockId, bool readOnly,
        DocumentBlockLayout layout, double top, Func<int, double, double> y)
    {
        foreach (var continuation in layout.TableContinuations)
        {
            html.Append(CultureInfo.InvariantCulture,
                $"<div data-table-continuation style='position:absolute;left:0;width:100%;"
                + $"top:{N(y(continuation.PageIndex, continuation.TopMm) - top)}px;"
                + $"line-height:{Mm(continuation.HeightMm)};text-align:{continuation.Paragraph.Alignment.ToString().ToLowerInvariant()};"
                + $"{H(Font(continuation.Paragraph))}'>{H(continuation.Text)}</div>");
        }
        foreach (var row in layout.Rows)
        {
            if (row.RepeatedHeaderTopMm is { } headerTop)
            {
                var header = layout.Rows[0];
                var headerCells = header.Cells.Select(cell => cell with
                {
                    Lines = cell.Lines.Select(line => line with
                    {
                        PageIndex = row.PageIndex, TopMm = headerTop + line.TopMm - header.TopMm
                    }).ToArray()
                }).ToArray();
                TableRow(html, table, blockId, true, layout, header with
                {
                    PageIndex = row.PageIndex, EndPageIndex = row.PageIndex,
                    TopMm = headerTop, Cells = headerCells, RepeatedHeaderTopMm = null
                }, top, y, repeated: true);
            }
            TableRow(html, table, blockId, readOnly, layout, row, top, y);
        }
    }

    private static void TableRow(StringBuilder html, DocumentTable table, Guid? blockId, bool readOnly,
        DocumentBlockLayout layout, DocumentTableRowLayout row, double top, Func<int, double, double> y, bool repeated = false)
    {
        var left = 0d;
        foreach (var cell in row.Cells)
        {
            var width = layout.WidthMm * (double)(table.ColumnWidthsPercent?[cell.ColumnIndex] ?? 100m / table.Rows[row.RowIndex].Count) / 100;
            var text = table.Rows[row.RowIndex][cell.ColumnIndex];
            var paragraph = cell.Paragraph ?? ParagraphStyleDefinition.Body();
            html.Append(CultureInfo.InvariantCulture,
                $"<div role='cell' style='position:absolute;left:{Mm(left)};top:{N(y(row.PageIndex, row.TopMm) - top)}px;"
                + $"width:{Mm(width)};height:{Mm(row.HeightMm)};border:1px solid;box-sizing:border-box;{H(Font(paragraph))}'>");
            html.Append(CultureInfo.InvariantCulture,
                $"<div contenteditable='{(!readOnly).ToString().ToLowerInvariant()}' data-readonly='{readOnly.ToString().ToLowerInvariant()}' "
                + $"data-cell data-table-path='' data-block-id='{blockId}' data-row='{row.RowIndex}' data-column='{cell.ColumnIndex}' style='position:relative;"
                + $"height:100%' {(repeated ? "data-repeated-header" : "")}>");
            foreach (var line in cell.Lines)
            {
                var end = Math.Min(text.Length, line.Offset + line.Length);
                html.Append(CultureInfo.InvariantCulture,
                    $"<span data-line data-offset='{line.Offset}' style='position:absolute;white-space:pre;left:1mm;right:1mm;"
                    + $"top:{N(y(line.PageIndex, line.TopMm) - y(row.PageIndex, row.TopMm))}px;line-height:{Mm(line.HeightMm)};"
                    + $"text-align:{paragraph.Alignment.ToString().ToLowerInvariant()}'>{H(text[line.Offset..end])}");
                if (line.Length == 0) html.Append("<br>");
                html.Append("</span>");
            }
            html.Append("</div>");
            if (!readOnly)
            {
                html.Append(CultureInfo.InvariantCulture,
                    $"<details data-cell-controls style='position:absolute;right:0;top:0;z-index:4;font:11px Arial'>"
                    + $"<summary aria-label='Параметры ячейки {row.RowIndex + 1}:{cell.ColumnIndex + 1}'>⋮</summary>"
                    + $"<div style='background:white;padding:6px;min-width:160px'>");
                foreach (var (action, label) in new[] { ("AddNestedTable", "Вложенная таблица"), ("RemoveNestedTable", "Убрать вложенную таблицу") })
                    html.Append(CultureInfo.InvariantCulture,
                        $"<button type='button' data-edit-action='{action}' data-block-id='{blockId}' "
                        + $"data-row='{row.RowIndex}' data-column='{cell.ColumnIndex}'>{label}</button>");
                html.Append(CultureInfo.InvariantCulture,
                    $"<label>Ширина столбца, %<input type='number' data-edit-field='SetColumnWidth' data-block-id='{blockId}' "
                    + $"data-column='{cell.ColumnIndex}' value='{N(width / layout.WidthMm * 100)}'></label>"
                    + $"<label>Высота строки, мм<input type='number' data-edit-field='SetRowHeight' data-block-id='{blockId}' "
                    + $"data-row='{row.RowIndex}' value='{N((double)(table.RowHeightsMm?[row.RowIndex] ?? 0))}'></label>"
                    + $"<label>Изображение в ячейке<input type='file' accept='image/png,image/jpeg' data-cell-image data-block-id='{blockId}' "
                    + $"data-row='{row.RowIndex}' data-column='{cell.ColumnIndex}'></label></div></details>");
            }
            var embedded = table.CellContents?.ElementAtOrDefault(row.RowIndex)?.ElementAtOrDefault(cell.ColumnIndex);
            if (embedded is not null)
            {
                var last = cell.Lines.Count == 0 ? null : cell.Lines[^1];
                var afterText = last is null ? 0 : y(last.PageIndex, last.TopMm + last.HeightMm) - y(row.PageIndex, row.TopMm);
                html.Append(CultureInfo.InvariantCulture, $"<div style='position:absolute;top:{N(afterText)}px;width:100%'>");
                if (embedded.NestedTable is { } nested) Table(html, nested, blockId, readOnly, row.RowIndex + ":" + cell.ColumnIndex);
                foreach (var image in embedded.Images)
                    html.Append(CultureInfo.InvariantCulture,
                        $"<img alt='{H(image.AltText)}' src='data:{H(image.ContentType)};base64,{H(image.DataBase64)}' style='display:block;"
                        + $"width:{Mm((double)image.WidthMm)};max-width:100%;height:auto'>");
                html.Append("</div>");
            }
            html.Append("</div>");
            left += width;
        }
    }

    private static void Table(StringBuilder html, DocumentTable table, Guid? blockId, bool readOnly, string tablePath = "")
    {
        if (!readOnly) TableControls(html, blockId, tablePath);
        html.Append("<table style='border-collapse:collapse;table-layout:fixed;width:100%;overflow-wrap:anywhere'>");
        for (var row = 0; row < table.Rows.Count; row++)
        {
            html.Append("<tr>");
            for (var column = 0; column < table.Rows[row].Count; column++)
            {
                var columnWidth = table.ColumnWidthsPercent?.ElementAtOrDefault(column) ?? 100m / table.Rows[row].Count;
                html.Append(CultureInfo.InvariantCulture, $"<td style='border:1px solid;padding:1mm;vertical-align:top;width:{N((double)columnWidth)}%'>");
                html.Append(CultureInfo.InvariantCulture,
                    $"<div contenteditable='{(!readOnly).ToString().ToLowerInvariant()}' data-cell data-block-id='{blockId}' "
                    + $"data-row='{row}' data-column='{column}'>{H(table.Rows[row][column])}</div>");
                var embedded = table.CellContents?.ElementAtOrDefault(row)?.ElementAtOrDefault(column);
                if (embedded?.NestedTable is { } nested) Table(html, nested, blockId, readOnly, tablePath + "/" + row + ":" + column);
                if (embedded is not null)
                    foreach (var image in embedded.Images)
                        html.Append(CultureInfo.InvariantCulture,
                            $"<img alt='{H(image.AltText)}' src='data:{H(image.ContentType)};base64,{H(image.DataBase64)}' style='width:{Mm((double)image.WidthMm)};"
                            + $"max-width:100%;height:auto'>");
                html.Append("</td>");
            }
            html.Append("</tr>");
        }
        html.Append("</table>");
    }
    private static string Font(ParagraphStyleDefinition style) =>
        $"font-family:\"{style.FontFamily.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal)}\";font-size:{N((double)style.FontSizePt)}pt;color:{style.Color};font-weight:{(style.Bold ? "700" : "400")};font-style:{(style.Italic ? "italic" : "normal")};";
    private static void Runs(StringBuilder html, IEnumerable<DocumentTextRun> runs)
    {
        foreach (var run in runs)
        {
            var bold = run.Bold is null ? "" : $"font-weight:{(run.Bold.Value ? "700" : "400")};";
            var font = run.Formatting is null ? "" : Font(run.Formatting);
            var safeLink = run.Link is not null && (run.Link.StartsWith('#')
                || Uri.TryCreate(run.Link, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https" or "mailto");
            html.Append(CultureInfo.InvariantCulture, $"<span style='{H(font + bold)}'>");
            if (safeLink) html.Append(CultureInfo.InvariantCulture, $"<a href='{H(run.Link)}' rel='noopener noreferrer'>{H(run.Text)}</a>");
            else html.Append(H(run.Text));
            html.Append("</span>");
        }
    }
}
