// Проверяет таблицы, изображения и другие объекты содержимого документа.
using DiplomaGit.Application.Contracts.Documents.Models;

namespace DiplomaGit.Application.Documents.Validation;

internal static class DocumentObjectValidation
{
    private const int MaximumTableNestingDepth = 4;
    private const int MaximumTableCells = 2_000;

    internal static bool IsValid(DocumentBlock block, bool validateImageData = true)
    {
        if (block is null)
            return true; // NotNull has its own diagnostic.
        // Imported opaque objects are verified against the original package by UpdateImported.
        // Their image formats and table geometry are not restricted to the editor's creation subset.
        if (block.SourceId is not null && block.IsReadOnly)
            return true;
        if ((block.Type is DocumentBlockType.Table or DocumentBlockType.Image or DocumentBlockType.Footnote
            or DocumentBlockType.TableOfContents or DocumentBlockType.PageBreak) && block.Bookmark is not null)
            return false;
        if (block.Type == DocumentBlockType.Table)
        {
            var cellCount = 0;
            var characterCount = 0L;

            return block.Image is null
                && block.Text == string.Empty
                && block.Runs is null
                && block.Table is not null
                && IsValidTable(
                    block.Table,
                    depth: 1,
                    validateImageData,
                    ref cellCount,
                    ref characterCount);
        }

        if (block.Type == DocumentBlockType.Image)
        {
            if (block.Table is not null || block.Text != string.Empty || block.Runs is not null
                || block.Image is not { } image
                || !IsValidImage(image, validateImageData))
                return false;

            return true;
        }
        return block.Table is null && block.Image is null
            && (block.Type is not (DocumentBlockType.TableOfContents or DocumentBlockType.PageBreak)
                || block.Text == string.Empty && block.Runs is null);
    }

    internal static long CountTableCharacters(DocumentTable table)
    {
        var ownCharacters = table.Rows?.Sum(row =>
            row?.Sum(cell => (long)(cell?.Length ?? 0)) ?? 0) ?? 0;

        return ownCharacters + EnumerateNestedTables(table).Sum(CountTableCharacters);
    }

    internal static IEnumerable<DocumentImage> EnumerateTableImages(DocumentTable table)
    {
        if (table.CellContents is null)
        {
            yield break;
        }

        foreach (var cell in table.CellContents
            .Where(row => row is not null)
            .SelectMany(row => row)
            .Where(cell => cell is not null))
        {
            foreach (var image in cell.Images ?? [])
            {
                yield return image;
            }

            if (cell.NestedTable is null)
            {
                continue;
            }

            foreach (var image in EnumerateTableImages(cell.NestedTable))
            {
                yield return image;
            }
        }
    }

    private static IEnumerable<DocumentTable> EnumerateNestedTables(DocumentTable table) =>
        table.CellContents is null
            ? []
            : table.CellContents
                .Where(row => row is not null)
                .SelectMany(row => row)
                .Where(cell => cell?.NestedTable is not null)
                .Select(cell => cell.NestedTable!);

    private static bool IsValidTable(
        DocumentTable table,
        int depth,
        bool validateImageData,
        ref int cellCount,
        ref long characterCount)
    {
        if (depth > MaximumTableNestingDepth
            || table.Rows is not { Count: >= 1 and <= 100 } rows
            || rows[0] is not { Count: >= 1 and <= 20 })
        {
            return false;
        }

        var columnCount = rows[0].Count;
        if (table.ColumnWidthsPercent is { } widths
            && (widths.Count != columnCount || widths.Any(width => width <= 0 || width > 100)
                || Math.Abs(widths.Sum() - 100) > 0.1m)
            || table.RowHeightsMm is { } heights
            && (heights.Count != rows.Count || heights.Any(height => height < 0 || height > 500)))
        {
            return false;
        }

        if (rows.Any(row => row is null
                || row.Count != columnCount
                || row.Any(cell => cell is null || cell.Length > 10_000)))
        {
            return false;
        }

        cellCount += rows.Count * columnCount;
        characterCount += rows.Sum(row => row.Sum(cell => (long)cell.Length));
        if (cellCount > MaximumTableCells || characterCount > 200_000)
        {
            return false;
        }

        if (table.CellContents is null)
        {
            return true;
        }

        if (table.CellContents.Count != rows.Count
            || table.CellContents.Select((row, index) =>
                row is null || row.Count != rows[index].Count || row.Any(cell => cell is null)).Any(invalid => invalid))
        {
            return false;
        }

        foreach (var cell in table.CellContents.SelectMany(row => row))
        {
            if (cell.Images is null
                || cell.Images.Count > 20
                || cell.Images.Any(image => image is null || !IsValidImage(image, validateImageData)))
            {
                return false;
            }

            if (cell.NestedTable is not null
                && !IsValidTable(cell.NestedTable, depth + 1, validateImageData, ref cellCount, ref characterCount))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsValidImage(DocumentImage image, bool validateImageData)
    {
        if (image.WidthMm is < 1 or > 500
            || image.HeightMm is < 1 or > 500
            || image.AltText is null
            || image.AltText.Length > 1_000
            || image.DataBase64 is null
            || validateImageData && image.DataBase64.Length > 2_800_000)
        {
            return false;
        }

        if (!validateImageData)
        {
            return image.ContentType is "image/png" or "image/jpeg";
        }

        try
        {
            var bytes = Convert.FromBase64String(image.DataBase64);
            return bytes.Length is >= 8 and <= 2_097_152 && (image.ContentType switch
            {
                "image/png" => bytes.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }),
                "image/jpeg" => bytes[0] == 255 && bytes[1] == 216 && bytes[2] == 255,
                _ => false
            });
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
