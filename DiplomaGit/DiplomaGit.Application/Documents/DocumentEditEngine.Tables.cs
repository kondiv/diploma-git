using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Application.Contracts.Documents.Requests;
using ErrorOr;

namespace DiplomaGit.Application.Documents;

public static partial class DocumentEditEngine
{
    private static ErrorOr<Result> EditTable(List<DocumentBlock> blocks, DocumentContent content,
        int index, EditDocumentRequest command)
    {
        var block = blocks[index];
        var path = new List<(int Row, int Column)>();
        foreach (var step in (command.TablePath ?? "").Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            var coordinates = step.Split(':');
            if (coordinates.Length != 2 || !int.TryParse(coordinates[0], out var row)
                || !int.TryParse(coordinates[1], out var column) || row < 0 || column < 0 || path.Count >= 4)
                return Invalid("Некорректный путь вложенной таблицы.");
            path.Add((row, column));
        }
        var table = block.Table!;
        foreach (var (row, column) in path)
        {
            if (table.CellContents?.ElementAtOrDefault(row)?.ElementAtOrDefault(column)?.NestedTable is not { } nested)
                return Invalid("Вложенная таблица больше не существует.");
            table = nested;
        }
        var rows = table.Rows.Select(row => row.ToList()).ToList();
        var contents = table.Rows.Select((row, ri) => row.Select((_, ci) =>
            table.CellContents?.ElementAtOrDefault(ri)?.ElementAtOrDefault(ci) ?? new DocumentTableCellContent()).ToList()).ToList();
        var formatting = table.CellFormatting?.Select(row => row.ToList()).ToList();
        var widths = table.ColumnWidthsPercent?.ToList();
        var heights = table.RowHeightsMm?.ToList();
        var focus = 0;
        var cellExists = command.Row >= 0 && command.Row < rows.Count && command.Column >= 0 && command.Column < rows[command.Row].Count;
        switch (command.Action)
        {
            case "ReplaceCellText":
            case "DeleteCellBackward":
            case "DeleteCellForward":
                if (!cellExists) return Invalid("Ячейка больше не существует.");
                var text = rows[command.Row][command.Column];
                var start = command.Start;
                var end = command.End;
                if (start < 0 || end < start || end > text.Length) return Invalid("Выделение ячейки устарело.");
                if (start == end && command.Action == "DeleteCellBackward" && start > 0) start = PreviousTextElement(text, start);
                if (start == end && command.Action == "DeleteCellForward" && end < text.Length) end = NextTextElement(text, end);
                var inserted = command.Action == "ReplaceCellText" ? command.Text ?? "" : "";
                rows[command.Row][command.Column] = text[..start] + inserted + text[end..];
                focus = start + inserted.Length;
                break;
            case "AddTableRow":
                rows.Add(Enumerable.Repeat("", rows[0].Count).ToList());
                contents.Add(Enumerable.Range(0, rows[0].Count).Select(_ => new DocumentTableCellContent()).ToList());
                if (formatting is not null) formatting.Add(formatting[^1].ToList());
                heights?.Add(0);
                break;
            case "RemoveTableRow":
                if (rows.Count == 1) return Invalid("В таблице должна остаться строка.");
                rows.RemoveAt(rows.Count - 1);
                contents.RemoveAt(contents.Count - 1);
                formatting?.RemoveAt(formatting.Count - 1);
                heights?.RemoveAt(heights.Count - 1);
                break;
            case "AddTableColumn":
                for (var row = 0; row < rows.Count; row++)
                {
                    rows[row].Add("");
                    contents[row].Add(new DocumentTableCellContent());
                    if (formatting is not null) formatting[row].Add(formatting[row][^1]);
                }
                widths = null;
                break;
            case "RemoveTableColumn":
                if (rows[0].Count == 1) return Invalid("В таблице должен остаться столбец.");
                for (var row = 0; row < rows.Count; row++)
                {
                    rows[row].RemoveAt(rows[row].Count - 1);
                    contents[row].RemoveAt(contents[row].Count - 1);
                    formatting?[row].RemoveAt(formatting[row].Count - 1);
                }
                widths = null;
                break;
            case "ToggleTableHeader":
                table = table with { HeaderRow = !table.HeaderRow };
                break;
            case "SetColumnWidth":
                if (command.Column < 0 || command.Column >= rows[0].Count || command.Value is null or <= 0 or >= 100)
                    return Invalid("Ширина столбца должна быть между 0 и 100 процентами.");
                var count = rows[0].Count;
                if (count < 2) return Invalid("Единственный столбец занимает всю ширину.");
                widths ??= Enumerable.Repeat(100m / count, count).ToList();
                var remainingWidth = widths.Where((_, column) => column != command.Column).Sum();
                for (var column = 0; column < count; column++)
                    widths[column] = column == command.Column ? command.Value.Value
                        : widths[column] * (100 - command.Value.Value) / remainingWidth;
                widths[^1] += 100 - widths.Sum();
                break;
            case "SetRowHeight":
                if (command.Row < 0 || command.Row >= rows.Count || command.Value is null or < 0 or > 500)
                    return Invalid("Недопустимая высота строки.");
                heights ??= Enumerable.Repeat(0m, rows.Count).ToList();
                heights[command.Row] = command.Value.Value;
                break;
            case "AddNestedTable":
            case "RemoveNestedTable":
                if (!cellExists) return Invalid("Выберите ячейку.");
                contents[command.Row][command.Column] = contents[command.Row][command.Column] with
                {
                    NestedTable = command.Action == "RemoveNestedTable" ? null
                        : new DocumentTable { Rows = [new[] { "", "" }, new[] { "", "" }] }
                };
                break;
            case "AddCellImage":
                if (!cellExists) return Invalid("Выберите ячейку.");
                var image = ReadImage(command);
                if (image.IsError) return image.Errors;
                contents[command.Row][command.Column] = contents[command.Row][command.Column] with
                {
                    Images = contents[command.Row][command.Column].Images.Append(image.Value!).ToArray()
                };
                break;
            case "RemoveCellImage":
                if (!cellExists) return Invalid("Выберите ячейку.");
                contents[command.Row][command.Column] = contents[command.Row][command.Column] with
                {
                    Images = contents[command.Row][command.Column].Images.Where((_, at) => at != command.ImageIndex).ToArray()
                };
                break;
            default: return Invalid("Неизвестная операция таблицы.");
        }
        var changed = table with
        {
            Rows = rows, CellContents = contents, CellFormatting = formatting,
            ColumnWidthsPercent = widths, RowHeightsMm = heights
        };
        DocumentTable ReplaceNested(DocumentTable current, int depth)
        {
            if (depth == path.Count) return changed;
            var (row, column) = path[depth];
            var cells = current.CellContents!.Select(items => items.ToArray()).ToArray();
            cells[row][column] = cells[row][column] with { NestedTable = ReplaceNested(cells[row][column].NestedTable!, depth + 1) };
            return current with { CellContents = cells };
        }
        blocks[index] = block with { Table = ReplaceNested(block.Table!, 0) };
        return Finish(blocks, content, block.BlockId, focus);
    }
}
