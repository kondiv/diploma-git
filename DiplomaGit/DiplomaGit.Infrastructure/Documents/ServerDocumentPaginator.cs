// Распределяет измеренные сервером строки, таблицы и изображения по страницам заданного размера.
using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Application.Documents;
using DiplomaGit.Domain.Documents;

namespace DiplomaGit.Infrastructure.Documents;

public sealed class ServerDocumentPaginator : IDocumentPaginator
{
    public DocumentLayout Calculate(
        DocumentContent content,
        DocumentStyleDefinition style,
        CancellationToken cancellationToken = default)
    {
        var page = style.Layout.Page;
        var shortSide = page.Size == PageSize.A3 ? 297d : 210d;
        var longSide = page.Size == PageSize.A3 ? 420d : 297d;
        var width = (double?)page.WidthMm
            ?? (page.Orientation == PageOrientation.Landscape ? longSide : shortSide);
        var height = (double?)page.HeightMm
            ?? (page.Orientation == PageOrientation.Landscape ? shortSide : longSide);
        var left = (double)(page.MarginLeftMm + page.GutterMm);
        var right = (double)page.MarginRightMm;
        var top = (double)page.MarginTopMm;
        var bottom = height - (double)page.MarginBottomMm;
        var bodyHeight = bottom - top;
        var bodyWidth = width - left - right;
        if (bodyHeight <= 0 || bodyWidth <= 0)
        {
            throw new ArgumentException("Поля не оставляют места для содержимого документа.", nameof(style));
        }

        var blocks = content.Blocks.ToArray();
        var sectionStyles = new List<DocumentStyleDefinition>();
        var currentStyle = style;
        var measured = new List<MeasuredDocumentBlock>();
        var numbering = new DocumentLayoutNumbering();
        var markers = blocks.Select(block => numbering.Next(block, style)).ToArray();
        var contentsText = ContentsText(blocks, markers, style);
        for (var index = 0; index < blocks.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            currentStyle = DocumentSectionStyle.Apply(currentStyle, blocks[index].PageSetup);
            sectionStyles.Add(currentStyle);
            var sectionPage = currentStyle.Layout.Page;
            var sectionWidth = sectionPage.WidthMm ?? (sectionPage.Orientation == PageOrientation.Landscape
                ? (sectionPage.Size == PageSize.A3 ? 420m : 297m)
                : (sectionPage.Size == PageSize.A3 ? 297m : 210m));
            measured.Add(MeasureBlock(blocks[index], currentStyle, (double)sectionWidth - left - right, markers[index], contentsText, WordDocumentFormatting.LayoutCaptionText(blocks[index], blocks, index, style)));
        }

        var result = new List<DocumentBlockLayout>();
        var warnings = new HashSet<string>();
        var pageIndex = 0;
        var pages = new List<DocumentPageLayout> { new(width, height) };
        var y = top;
        var previousAfter = 0d;

        void NextPage()
        {
            pageIndex++;
            pages.Add(new DocumentPageLayout(width, height));
            y = top;
            previousAfter = 0;
            if (pageIndex >= 2000)
            {
                throw new ArgumentException("Документ превышает ограничение 2000 страниц.", nameof(content));
            }
        }

        for (var index = 0; index < blocks.Length; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var block = blocks[index];
            if (block.PageSetup is not null)
            {
                if (index > 0 && y > top + 0.01) NextPage();
                var sectionPage = sectionStyles[index].Layout.Page;
                width = (double?)sectionPage.WidthMm ?? (double)(sectionPage.Orientation == PageOrientation.Landscape
                    ? (sectionPage.Size == PageSize.A3 ? 420 : 297)
                    : (sectionPage.Size == PageSize.A3 ? 297 : 210));
                height = (double?)sectionPage.HeightMm ?? (double)(sectionPage.Orientation == PageOrientation.Landscape
                    ? (sectionPage.Size == PageSize.A3 ? 297 : 210)
                    : (sectionPage.Size == PageSize.A3 ? 420 : 297));
                bottom = height - (double)page.MarginBottomMm;
                bodyHeight = bottom - top;
                bodyWidth = width - left - right;
                if (bodyHeight <= 0 || bodyWidth <= 0)
                    throw new ArgumentException("Поля не оставляют места для содержимого секции.", nameof(style));
                pages[pageIndex] = new DocumentPageLayout(width, height);
                previousAfter = 0;
            }
            var item = measured[index];
            if (block.Type == DocumentBlockType.PageBreak)
            {
                result.Add(CreateBlockLayout(index, pageIndex, y, item, [], [], false));
                NextPage();
                continue;
            }

            var importedChapter = block.SourceId is not null && block.Type == DocumentBlockType.Heading1;
            var sectionKind = block.Type switch
            {
                DocumentBlockType.Heading1 => DocumentSectionKind.Chapter,
                DocumentBlockType.StructuralHeading => DocumentSectionKind.Structural,
                DocumentBlockType.TableOfContents => DocumentSectionKind.TableOfContents,
                DocumentBlockType.AppendixLabel => DocumentSectionKind.Appendix,
                _ => (DocumentSectionKind?)null
            };
            var sectionStartsPage = sectionKind is not null && style.SectionOverrides
                .LastOrDefault(section => section.SectionKind == sectionKind)?.FirstBlockStartsOnNewPage == true;
            var followsContentsTitle = index > 0 && block.Type == DocumentBlockType.TableOfContents
                && blocks[index - 1].Text.Trim().ToUpperInvariant() is "СОДЕРЖАНИЕ" or "ОГЛАВЛЕНИЕ";
            if (!followsContentsTitle && (item.Style.PageBreakBefore || importedChapter || sectionStartsPage) && y > top + 0.01)
            {
                NextPage();
            }

            var spacing = Math.Max(previousAfter, (double)item.Style.SpaceBeforeMm);
            var keepTable = false;
            var atomic = block.Image is not null || item.TableRows.Count == 0 && item.Style.KeepLinesTogether
                || block.Type == DocumentBlockType.TableOfContents && item.HeightMm <= bodyHeight;
            var followsCaption = item.TableRows.Count > 0 && index > 0 && blocks[index - 1].KeepWithNextBlock;
            var needed = block.Type == DocumentBlockType.TableOfContents && block.ImportedContents is { } tocEntries
                ? Math.Min(item.HeightMm, DocumentTextMeasurer.Height(tocEntries.FirstOrDefault()?.Formatting ?? item.Style))
                : item.HeightMm;
            if (!atomic && item.TableRows.Count > 0)
            {
                needed = TableStartHeight(item, bodyHeight - item.CaptionHeightMm);
                if (item.CaptionAbove)
                {
                    needed += item.CaptionHeightMm;
                }
            }
            else if (!atomic && item.Lines.Count > 0)
            {
                needed = item.Lines[0].HeightMm;
            }
            var isContentsTitle = block.Text.Trim().ToUpperInvariant() is "СОДЕРЖАНИЕ" or "ОГЛАВЛЕНИЕ";
            if ((item.Style.KeepWithNext || block.KeepWithNextBlock || isContentsTitle) && index + 1 < blocks.Length
                && blocks[index + 1].PageSetup is null)
            {
                var next = measured[index + 1];
                var nextFragment = (block.Image is not null && block.KeepWithNextBlock || isContentsTitle) && next.HeightMm <= bodyHeight
                    ? next.HeightMm
                    : blocks[index + 1].Type == DocumentBlockType.TableOfContents ? DocumentTextMeasurer.Height(blocks[index + 1].ImportedContents?.FirstOrDefault()?.Formatting ?? next.Style)
                    : next.TableRows.Count > 0 ? next.CaptionHeightMm + TableStartHeight(next, bodyHeight - item.HeightMm - next.CaptionHeightMm)
                    : next.Lines.Count > 0 ? next.Lines[0].HeightMm : next.HeightMm;
                needed = item.HeightMm + Math.Max((double)item.Style.SpaceAfterMm, (double)next.Style.SpaceBeforeMm)
                    + nextFragment;
            }

            var startsWithOversizedRow = item.TableRows.Count > 0
                && item.TableRows[0].HeightMm > bodyHeight - item.CaptionHeightMm
                && (item.CaptionAbove || followsCaption);
            if (startsWithOversizedRow)
                needed = item.CaptionHeightMm + TableStartHeight(item, bodyHeight - item.CaptionHeightMm);
            if (!(startsWithOversizedRow && followsCaption) && y > top + 0.01
                && y + spacing + Math.Min(needed, bodyHeight) > bottom + 0.01)
            {
                NextPage();
                spacing = 0;
            }

            y += spacing;
            var firstPage = pageIndex;
            var firstTop = y;
            var lines = new List<DocumentLineLayout>();
            var rows = new List<DocumentTableRowLayout>();
            var continuations = new List<DocumentTableContinuationLayout>();
            var continuationStyle = index > 0 && blocks[index - 1].KeepWithNextBlock
                ? blocks[index - 1].Formatting ?? style.BlockStyles.Get(SemanticBlockKind.TableCaption).Paragraph
                : item.CaptionParagraph ?? style.BlockStyles.Get(SemanticBlockKind.TableCaption).Paragraph;
            var captionText = item.CaptionText ?? (index > 0 && blocks[index - 1].KeepWithNextBlock ? blocks[index - 1].Text : "");
            var captionNumber = System.Text.RegularExpressions.Regex.Match(captionText,
                @"(?:Таблица|таблицы|Table)\s+([\p{L}\d]+(?:\.[\p{L}\d]+)*)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            var continuationText = captionNumber.Success ? "Продолжение Таблицы " + captionNumber.Groups[1].Value : null;
            var continuationHeight = continuationText is null ? 0 : DocumentTextMeasurer.Height(continuationStyle)
                + (double)(continuationStyle.SpaceBeforeMm + continuationStyle.SpaceAfterMm);
            void AddContinuation(int targetPage)
            {
                if (continuationText is not null && continuations.All(value => value.PageIndex != targetPage))
                    continuations.Add(new DocumentTableContinuationLayout(targetPage, top, continuationHeight, continuationText, continuationStyle));
            }
            var contentsEntries = new List<DocumentContentsEntryLayout>();
            if (block.Type == DocumentBlockType.TableOfContents && block.ImportedContents is { } importedEntries)
            {
                var entryIndex = 0;
                foreach (var entry in importedEntries)
                {
                    var entryLines = DocumentTextMeasurer.Lines(entry.Text, entry.Formatting,
                        Math.Max(1, bodyWidth - (double)(entry.Formatting.LeftIndentMm + entry.Formatting.RightIndentMm) - 10), entry.Runs);
                    y += (double)entry.Formatting.SpaceBeforeMm;
                    var placedLines = new List<DocumentLineLayout>();
                    foreach (var line in entryLines)
                    {
                        if (y + line.HeightMm > bottom + 0.01) NextPage();
                        placedLines.Add(new DocumentLineLayout(line.Offset, line.Length, pageIndex, y, line.HeightMm));
                        y += line.HeightMm;
                    }
                    y += (double)entry.Formatting.SpaceAfterMm;
                    contentsEntries.Add(new DocumentContentsEntryLayout(entryIndex++, placedLines));
                }
            }

            for (var lineIndex = 0; lineIndex < item.Lines.Count; lineIndex++)
            {
                var line = item.Lines[lineIndex];
                if (line.HeightMm > bodyHeight)
                {
                    throw new ArgumentException("Строка текста не помещается между полями страницы.", nameof(style));
                }

                var remaining = item.Lines.Count - lineIndex;
                var minimum = item.Style.WidowControl && remaining > 1 ? line.HeightMm * 2 : line.HeightMm;
                if (y > top + 0.01 && y + minimum > bottom + 0.01)
                {
                    NextPage();
                }

                lines.Add(new DocumentLineLayout(line.Offset, line.Length, pageIndex, y, line.HeightMm));
                y += line.HeightMm;
            }

            if (item.CaptionAbove)
            {
                y += item.CaptionHeightMm;
            }

            for (var rowIndex = 0; rowIndex < item.TableRows.Count; rowIndex++)
            {
                var row = item.TableRows[rowIndex];
                var rowHeight = row.HeightMm;
                double? headerTop = null;
                var firstRowWithCaption = rowIndex == 0 && (item.CaptionAbove || followsCaption);
                if (!firstRowWithCaption && y > top + 0.01 && y + rowHeight > bottom + 0.01)
                {
                    NextPage();
                    if (rowIndex > 0)
                    {
                        AddContinuation(pageIndex);
                        y += continuationHeight;
                    }
                    if (rowIndex > 0 && block.Table?.HeaderRow == true
                        && style.BlockStyles.Get(SemanticBlockKind.Table).Table?.RepeatHeaderRow == true)
                    {
                        headerTop = y;
                        y += item.TableRows[0].HeightMm;
                    }
                }

                var placed = PlaceTableCells(row, pageIndex, y, top + continuationHeight, bottom, cancellationToken);
                for (var continuedPage = pageIndex + 1; continuedPage <= placed.EndPageIndex; continuedPage++)
                    AddContinuation(continuedPage);
                var physicalHeight = (placed.EndPageIndex - pageIndex) * height + placed.EndTopMm - y;
                rows.Add(new DocumentTableRowLayout(rowIndex, pageIndex, y, physicalHeight)
                {
                    Cells = placed.Cells,
                    RepeatedHeaderTopMm = headerTop,
                    EndPageIndex = placed.EndPageIndex
                });
                y = placed.EndTopMm;
                pageIndex = placed.EndPageIndex;
                while (pages.Count <= pageIndex) pages.Add(new DocumentPageLayout(width, height));
                if (placed.EndPageIndex > rows[^1].PageIndex)
                {
                    warnings.Add("Высокая строка таблицы перенесена по строкам текста; повтор заголовка внутри неё во внешнем DOCX может отличаться.");
                }
            }

            if (contentsEntries.Count == 0) y += item.ObjectHeightMm;
            if (!item.CaptionAbove)
            {
                y += item.CaptionHeightMm;
            }

            if (item.HeightMm > bodyHeight && block.Image is not null)
            {
                warnings.Add("Изображение с подписью выше рабочей области страницы. Уменьшите размер изображения.");
            }

            var resolved = DocumentTextMeasurer.ResolvedFamily(item.Style);
            if (!string.Equals(resolved, item.Style.FontFamily, StringComparison.OrdinalIgnoreCase))
            {
                warnings.Add($"Шрифт «{item.Style.FontFamily}» измерен серверной заменой «{resolved}».");
            }

            result.Add(CreateBlockLayout(index, firstPage, firstTop, item, lines, rows, keepTable) with
            {
                ContentsEntries = contentsEntries,
                TableContinuations = continuations
            });
            previousAfter = (double)item.Style.SpaceAfterMm;
            if (block.PageBreakAfter)
            {
                NextPage();
            }
        }

        if (page.Columns.Count > 1)
        {
            warnings.Add("Многоколоночная вёрстка отображается в одной колонке; исходные настройки DOCX сохраняются.");
        }

        if (blocks.Any(block => block.Type is DocumentBlockType.Footnote or DocumentBlockType.TableOfContents))
        {
            warnings.Add("Поля оглавления и размещение сносок могут быть пересчитаны внешним редактором DOCX.");
        }

        return new DocumentLayout
        {
            Pages = pages,
            PageWidthMm = pages[0].WidthMm,
            PageHeightMm = pages[0].HeightMm,
            MarginTopMm = top,
            MarginBottomMm = height - bottom,
            MarginLeftMm = left,
            MarginRightMm = right,
            PageCount = pageIndex + 1,
            Blocks = result,
            Warnings = warnings.ToArray()
        };
    }

    private static double TableStartHeight(MeasuredDocumentBlock table, double availableHeight)
    {
        var firstRow = table.TableRows[0];
        if (firstRow.HeightMm <= availableHeight) return firstRow.HeightMm;
        return firstRow.Cells.Max(cell => cell.InsetTopMm + cell.InsetBottomMm
            + (cell.Lines.Count == 0 ? 0 : cell.Lines[0].HeightMm));
    }

    private static MeasuredDocumentBlock MeasureBlock(
        DocumentBlock block,
        DocumentStyleDefinition style,
        double bodyWidth,
        string? marker,
        IReadOnlyList<string> contentsText, string? actualCaptionText)
    {
        var definition = WordDocumentFormatting.GetBlockStyle(style, block.Type);
        var paragraph = block.Formatting ?? definition.Paragraph;
        if (block.Alignment is { } alignment) paragraph = paragraph with { Alignment = alignment };
        if (block.Formatting is null && definition.List is { } list)
        {
            paragraph = paragraph with
            {
                LeftIndentMm = list.LeftIndentMm + ((block.ListLevel ?? list.Level) - 1)
                    * (block.ListIncludeParentNumbers == true ? Math.Min(list.LevelIndentStepMm, 6.25m) : list.LevelIndentStepMm),
                FirstLineIndentMm = -list.HangingIndentMm
            };
        }
        if (block.Alignment is not null || paragraph.Alignment is TextAlignment.Center or TextAlignment.Right)
        {
            paragraph = paragraph with { FirstLineIndentMm = 0, LeftIndentMm = 0, RightIndentMm = 0 };
        }
        var width = bodyWidth - (double)(paragraph.LeftIndentMm + paragraph.RightIndentMm);
        marker = block.Checked is { } isChecked ? isChecked ? "☑" : "☐" : marker;
        var item = new MeasuredDocumentBlock { Style = paragraph, WidthMm = width, Marker = marker };

        if (block.Table is { } table)
        {
            var settings = style.BlockStyles.Get(SemanticBlockKind.Table).Table ?? TableLayoutDefinition.Gost;
            var tableWidth = bodyWidth * (double)settings.WidthPercent / 100;
            var measuredRows = new List<MeasuredTableRow>();
            for (var row = 0; row < table.Rows.Count; row++)
            {
                var maxHeight = 0d;
                var measuredCells = new List<MeasuredTableCell>();
                for (var column = 0; column < table.Rows[row].Count; column++)
                {
                    var kind = row == 0 && table.HeaderRow ? SemanticBlockKind.TableHeader : SemanticBlockKind.TableCell;
                    var imported = table.CellFormatting is not null && row < table.CellFormatting.Count
                        && table.CellFormatting[row] is { } formats && column < formats.Count
                        ? formats[column] : null;
                    var cellStyle = imported ?? style.BlockStyles.Get(kind).Paragraph;
                    if (block.Alignment is { } cellAlignment)
                        cellStyle = cellStyle with
                        {
                            Alignment = cellAlignment, FirstLineIndentMm = 0, LeftIndentMm = 0, RightIndentMm = 0
                        };
                    var columnWidth = tableWidth * (double)(table.ColumnWidthsPercent?[column] ?? 100m / table.Rows[row].Count) / 100;
                    var contentWidth = (double)TableCellGeometry.ContentWidthMm((decimal)columnWidth, settings);
                    var cellWidth = Math.Max(0.1, contentWidth - (double)(cellStyle.LeftIndentMm + cellStyle.RightIndentMm));
                    var cellLines = DocumentTextMeasurer.Lines(table.Rows[row][column], cellStyle, cellWidth);
                    var cellContent = table.CellContents is not null
                        && row < table.CellContents.Count
                        && column < table.CellContents[row].Count
                        ? table.CellContents[row][column]
                        : null;
                    var embeddedHeight = MeasureEmbeddedCellHeight(cellContent, style, contentWidth);
                    measuredCells.Add(new MeasuredTableCell(
                        column,
                        (double)(settings.CellPaddingMm + cellStyle.SpaceBeforeMm),
                        (double)(settings.CellPaddingMm + cellStyle.SpaceAfterMm)
                            + (double)settings.BorderWidthPt * 25.4 / 72,
                        cellLines,
                        embeddedHeight + Math.Max(0, (double)(table.RowHeightsMm?[row] ?? 0)
                            - cellLines.Sum(line => line.HeightMm) - embeddedHeight
                            - (double)(settings.CellPaddingMm * 2 + cellStyle.SpaceBeforeMm + cellStyle.SpaceAfterMm)))
                        { Paragraph = cellStyle });
                    maxHeight = Math.Max(maxHeight, cellLines.Sum(line => line.HeightMm)
                        + embeddedHeight
                        + (double)(cellStyle.SpaceBeforeMm + cellStyle.SpaceAfterMm));
                }

                var rowHeight = maxHeight + (double)settings.CellPaddingMm * 2
                    + (double)settings.BorderWidthPt * 25.4 / 72;
                rowHeight = Math.Max(rowHeight, (double)(table.RowHeightsMm?[row] ?? 0));
                measuredRows.Add(new MeasuredTableRow(rowHeight, measuredCells));
            }

            item = item with { WidthMm = tableWidth, TableRows = measuredRows };
        }
        else if (block.Image is { } image)
        {
            var maxWidth = bodyWidth * (double)(definition.ObjectLayout?.MaxWidthPercent ?? 100) / 100;
            var scale = Math.Min(1, maxWidth / (double)image.WidthMm);
            item = item with
            {
                ObjectWidthMm = (double)image.WidthMm * scale,
                ObjectHeightMm = (double)image.HeightMm * scale
            };
        }
        else if (block.Type == DocumentBlockType.TableOfContents)
        {
            item = item with
            {
                ObjectHeightMm = block.ImportedContents is { } entries
                    ? entries.Sum(entry => DocumentTextMeasurer.Lines(entry.Text, entry.Formatting,
                        Math.Max(1, bodyWidth - (double)(entry.Formatting.LeftIndentMm + entry.Formatting.RightIndentMm) - 10), entry.Runs)
                        .Sum(line => line.HeightMm) + (double)(entry.Formatting.SpaceBeforeMm + entry.Formatting.SpaceAfterMm))
                    : contentsText.Sum(text => DocumentTextMeasurer.Lines(text, paragraph, width).Sum(line => line.HeightMm))
            };
        }
        else if (block.Type != DocumentBlockType.PageBreak)
        {
            var markerWidth = marker is null ? 0 : DocumentTextMeasurer.PrefixWidth(marker + " ", paragraph);
            item = item with
            {
                Lines = DocumentTextMeasurer.Lines(block.Text, paragraph, width, block.Runs, markerWidth)
            };
        }

        if (block.Table is not null || block.Image is not null)
        {
            var captionKind = block.Table is not null ? SemanticBlockKind.TableCaption : SemanticBlockKind.FigureCaption;
            var caption = style.BlockStyles.Get(captionKind);
            var captionText = actualCaptionText;
            if (captionText is not null)
            {
                var captionLines = DocumentTextMeasurer.Lines(captionText, block.ImportedImageCaption?.Formatting ?? caption.Paragraph, bodyWidth);
                item = item with
                {
                    CaptionText = captionText,
                    CaptionParagraph = block.ImportedImageCaption?.Formatting ?? caption.Paragraph,
                    CaptionAbove = block.ImportedImageCaption?.BeforeImage ?? caption.Caption?.Position == CaptionPosition.Above,
                    CaptionHeightMm = captionLines.Sum(line => line.HeightMm)
                        + (double)(caption.Paragraph.SpaceBeforeMm + caption.Paragraph.SpaceAfterMm)
                };
            }
            else if (block.ImportedImageCaption is { } importedCaption)
            {
                var captionLines = DocumentTextMeasurer.Lines(importedCaption.Text,
                    importedCaption.Formatting, bodyWidth, importedCaption.Runs);
                item = item with
                {
                    CaptionAbove = importedCaption.BeforeImage,
                    CaptionHeightMm = captionLines.Sum(line => line.HeightMm)
                        + (double)(importedCaption.Formatting.SpaceBeforeMm + importedCaption.Formatting.SpaceAfterMm)
                };
            }
        }

        return item;
    }

    private static double MeasureEmbeddedCellHeight(
        DocumentTableCellContent? content,
        DocumentStyleDefinition style,
        double availableWidthMm)
    {
        if (content is null)
        {
            return 0;
        }

        var imagesHeight = content.Images.Sum(image =>
        {
            var scale = Math.Min(1, availableWidthMm / (double)image.WidthMm);
            return (double)image.HeightMm * scale;
        });

        return imagesHeight + MeasureNestedTableHeight(content.NestedTable, style, availableWidthMm);
    }

    private static double MeasureNestedTableHeight(
        DocumentTable? table,
        DocumentStyleDefinition style,
        double availableWidthMm)
    {
        if (table is null)
        {
            return 0;
        }

        var settings = style.BlockStyles.Get(SemanticBlockKind.Table).Table ?? TableLayoutDefinition.Gost;
        var tableWidth = availableWidthMm * (double)settings.WidthPercent / 100;
        var totalHeight = 0d;

        for (var rowIndex = 0; rowIndex < table.Rows.Count; rowIndex++)
        {
            var rowHeight = 0d;
            for (var columnIndex = 0; columnIndex < table.Rows[rowIndex].Count; columnIndex++)
            {
                var kind = rowIndex == 0 && table.HeaderRow
                    ? SemanticBlockKind.TableHeader
                    : SemanticBlockKind.TableCell;
                var cellStyle = style.BlockStyles.Get(kind).Paragraph;
                var columnWidth = tableWidth * (double)(table.ColumnWidthsPercent?[columnIndex] ?? 100m / table.Rows[rowIndex].Count) / 100;
                var contentWidth = (double)TableCellGeometry.ContentWidthMm((decimal)columnWidth, settings);
                var cellWidth = Math.Max(0.1, contentWidth - (double)(cellStyle.LeftIndentMm + cellStyle.RightIndentMm));
                var textHeight = DocumentTextMeasurer
                    .Lines(table.Rows[rowIndex][columnIndex], cellStyle, cellWidth)
                    .Sum(line => line.HeightMm);
                var content = table.CellContents is not null
                    && rowIndex < table.CellContents.Count
                    && columnIndex < table.CellContents[rowIndex].Count
                    ? table.CellContents[rowIndex][columnIndex]
                    : null;
                var contentHeight = MeasureEmbeddedCellHeight(content, style, contentWidth);
                rowHeight = Math.Max(
                    rowHeight,
                    textHeight
                    + contentHeight
                    + (double)(cellStyle.SpaceBeforeMm + cellStyle.SpaceAfterMm)
                    + (double)settings.CellPaddingMm * 2);
            }

            totalHeight += Math.Max(rowHeight, (double)(table.RowHeightsMm?[rowIndex] ?? 0))
                + (double)settings.BorderWidthPt * 25.4 / 72;
        }

        return totalHeight;
    }

    private static List<string> ContentsText(
        DocumentBlock[] blocks,
        string?[] markers,
        DocumentStyleDefinition style)
    {
        var rules = style.Rules.TableOfContents;
        var entries = new List<string>();
        for (var index = 0; index < blocks.Length; index++)
        {
            var block = blocks[index];
            var structural = block.Type == DocumentBlockType.StructuralHeading
                && rules.IncludeStructuralHeadings
                && block.Text.Trim().ToUpperInvariant() is not ("СОДЕРЖАНИЕ" or "ОГЛАВЛЕНИЕ");
            var name = block.Type.ToString();
            var heading = name.StartsWith("Heading", StringComparison.Ordinal)
                && int.TryParse(name[7..], out var level)
                && level >= rules.MinimumHeadingLevel && level <= rules.MaximumHeadingLevel;
            if (structural || heading)
            {
                entries.Add($"{markers[index]?.TrimEnd()} {block.Text}");
            }
        }

        return entries;
    }

    private static PlacedTableCells PlaceTableCells(
        MeasuredTableRow row,
        int firstPage,
        double firstTop,
        double pageTop,
        double pageBottom,
        CancellationToken cancellationToken)
    {
        var cells = new List<DocumentTableCellLayout>();
        var endPage = firstPage;
        var endTop = firstTop;
        foreach (var cell in row.Cells)
        {
            var page = firstPage;
            var top = firstTop + cell.InsetTopMm;
            var lines = new List<DocumentLineLayout>();
            foreach (var line in cell.Lines)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (line.HeightMm + cell.InsetTopMm + cell.InsetBottomMm > pageBottom - pageTop)
                {
                    throw new ArgumentException("Строка текста ячейки не помещается между полями страницы.");
                }

                if (top + line.HeightMm + cell.InsetBottomMm > pageBottom + 0.01)
                {
                    page++;
                    top = pageTop + cell.InsetTopMm;
                    if (page >= 2000)
                    {
                        throw new ArgumentException("Документ превышает ограничение 2000 страниц.");
                    }
                }

                lines.Add(new DocumentLineLayout(line.Offset, line.Length, page, top, line.HeightMm));
                top += line.HeightMm;
            }

            top += cell.EmbeddedHeightMm;
            top += cell.InsetBottomMm;
            if (page > endPage || page == endPage && top > endTop)
            {
                endPage = page;
                endTop = top;
            }

            cells.Add(new DocumentTableCellLayout(cell.ColumnIndex, lines) { Paragraph = cell.Paragraph });
        }

        return new PlacedTableCells(cells, endPage, endTop);
    }

    private static DocumentBlockLayout CreateBlockLayout(
        int index,
        int pageIndex,
        double top,
        MeasuredDocumentBlock item,
        IReadOnlyList<DocumentLineLayout> lines,
        IReadOnlyList<DocumentTableRowLayout> rows,
        bool keepTable)
    {
        return new DocumentBlockLayout
        {
            Paragraph = item.Style,
            CaptionText = item.CaptionText,
            CaptionParagraph = item.CaptionParagraph,
            CaptionHeightMm = item.CaptionHeightMm,
            CaptionAbove = item.CaptionAbove,
            BlockIndex = index,
            PageIndex = pageIndex,
            TopMm = top,
            HeightMm = item.HeightMm,
            WidthMm = item.WidthMm,
            LineHeightMm = DocumentTextMeasurer.Height(item.Style),
            FontFamily = item.Style.FontFamily,
            Lines = lines,
            Rows = rows,
            KeepTableTogether = keepTable,
            Marker = item.Marker,
            ObjectWidthMm = item.ObjectWidthMm,
            ObjectHeightMm = item.ObjectHeightMm
        };
    }
}
