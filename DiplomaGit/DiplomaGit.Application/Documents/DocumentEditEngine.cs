using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Application.Contracts.Documents.Requests;
using ErrorOr;
using System.Globalization;
using System.Buffers.Binary;

namespace DiplomaGit.Application.Documents;

/// <summary>Единственное место преобразования текста по командам редактора.</summary>
public static partial class DocumentEditEngine
{
    public sealed record Result(DocumentContent Content, Guid? FocusBlockId, int FocusOffset);

    public static ErrorOr<Result> ApplyCommands(DocumentContent content, EditDocumentRequest request)
    {
        if (request.Action != "Batch") return Apply(content, request);
        if (request.Commands is null || request.Commands.Count is < 1 or > 64)
            return Invalid("Пакет должен содержать от 1 до 64 команд.");
        var result = new Result(content, null, 0);
        foreach (var captured in request.Commands)
        {
            if (captured.Commands is not null || captured.Action is not ("SetInlineContent" or "ReplaceText" or "DeleteBackward" or "DeleteForward"
                or "Split" or "ReplaceCellText" or "DeleteCellBackward" or "DeleteCellForward"))
                return Invalid("Пакет может содержать только команды ввода текста.");
            var command = captured;
            if (command.ContinueFromPrevious)
            {
                if (result.FocusBlockId is null) return Invalid("У первой команды должна быть позиция выделения.");
                command = command with
                {
                    BlockId = result.FocusBlockId, EndBlockId = null,
                    Start = result.FocusOffset, End = result.FocusOffset
                };
            }
            var edited = Apply(result.Content, command);
            if (edited.IsError) return edited.Errors;
            result = edited.Value;
        }
        return result;
    }

    public static ErrorOr<Result> Apply(DocumentContent content, EditDocumentRequest command)
    {
        var blocks = content.Blocks.ToList();
        var index = blocks.FindIndex(block => block.BlockId == command.BlockId);
        if (index < 0 && blocks.Count == 0 && command.Action is "ReplaceText" or "SetInlineContent")
        {
            blocks.Add(new DocumentBlock { BlockId = Guid.CreateVersion7(), Type = DocumentBlockType.Paragraph, Text = "" });
            index = 0;
        }
        var inserts = command.Action is "InsertObject" or "InsertImage" or "UpdateContents";
        if (index < 0 && !inserts && command.Action != "Rename")
            return Invalid("Блок больше не существует.");
        if (command.Action == "Rename") return new Result(content, null, 0);
        if (inserts)
        {
            if (command.Action == "UpdateContents" && blocks.Any(block => block.Type == DocumentBlockType.TableOfContents))
                return new Result(content, command.BlockId, command.Start);
            var type = command.Action == "InsertImage" ? DocumentBlockType.Image
                : command.Action == "UpdateContents" ? DocumentBlockType.TableOfContents : command.Type;
            if (type is not (DocumentBlockType.Image or DocumentBlockType.Table or DocumentBlockType.TableOfContents
                or DocumentBlockType.Footnote or DocumentBlockType.PageBreak))
                return Invalid("Неизвестный объект.");
            var imageResult = type == DocumentBlockType.Image ? ReadImage(command) : (ErrorOr<DocumentImage?>)(DocumentImage?)null;
            if (imageResult.IsError) return imageResult.Errors;
            var added = new DocumentBlock
            {
                BlockId = Guid.CreateVersion7(), Type = type.Value, Text = "", Caption = command.Caption,
                Table = type == DocumentBlockType.Table ? new DocumentTable { Rows = [new[] { "", "" }, new[] { "", "" }] } : null,
                Image = imageResult.Value
            };
            var at = index < 0 ? blocks.Count : index + 1;
            blocks.Insert(at, added);
            blocks.Insert(at + 1, new DocumentBlock { BlockId = Guid.CreateVersion7(), Type = DocumentBlockType.Paragraph, Text = "" });
            return Finish(blocks, content, added.BlockId, 0);
        }
        var block = blocks[index];
        if (block.IsReadOnly) return Invalid("Этот объект импортирован только для чтения.");
        if (command.Action == "SetInlineContent")
        {
            if (block.Table is not null || block.Image is not null || command.Text is null || command.Runs is null
                || string.Concat(command.Runs.Select(run => run.Text)) != command.Text
                || command.Start < 0 || command.Start > command.Text.Length || command.End != command.Start)
                return Invalid("Некорректные текстовые фрагменты.");
            blocks[index] = block with { Text = command.Text, Runs = command.Runs };
            return Finish(blocks, content, block.BlockId, command.Start);
        }
        if (block.Table is not null && (command.Action.Contains("Table", StringComparison.Ordinal)
            || command.Action.Contains("Cell", StringComparison.Ordinal) || command.Action is "SetColumnWidth" or "SetRowHeight"))
            return EditTable(blocks, content, index, command);
        if (command.EndBlockId is { } endBlockId && endBlockId != block.BlockId)
        {
            var last = blocks.FindIndex(value => value.BlockId == endBlockId);
            if (last <= index || command.Start < 0 || command.Start > block.Text.Length
                || command.End < 0 || command.End > blocks[last].Text.Length)
                return Invalid("Выделение больше не соответствует документу.");
            var selected = blocks.GetRange(index, last - index + 1);
            if (selected.Any(value => value.IsReadOnly || value.Table is not null || value.Image is not null
                || value.Type is DocumentBlockType.TableOfContents or DocumentBlockType.PageBreak))
                return Invalid("Выделение включает сложный объект.");
            if (command.Action is "ToggleBold" or "SetAlignment" or "SetType")
            {
                for (var position = index; position <= last; position++)
                {
                    var value = blocks[position];
                    var single = Apply(new DocumentContent { Blocks = [value] }, command with
                    {
                        EndBlockId = null, BlockId = value.BlockId,
                        Start = position == index ? command.Start : 0,
                        End = position == last ? command.End : value.Text.Length
                    });
                    if (single.IsError) return single.Errors;
                    blocks[position] = single.Value.Content.Blocks.Single();
                }
                return Finish(blocks, content, block.BlockId, command.Start);
            }
            if (command.Action is not ("ReplaceText" or "Split" or "DeleteBackward" or "DeleteForward"))
                return Invalid("Эта команда применяется к одному абзацу.");
            var prefix = SliceRuns(block, 0, command.Start);
            var suffix = SliceRuns(blocks[last], command.End, blocks[last].Text.Length);
            block = block with
            {
                Text = block.Text[..command.Start] + blocks[last].Text[command.End..],
                Runs = prefix.Concat(suffix).ToArray()
            };
            blocks[index] = block;
            blocks.RemoveRange(index + 1, last - index);
            command = command with { EndBlockId = null, End = command.Start };
            if (command.Action is "DeleteBackward" or "DeleteForward")
                return Finish(blocks, content, block.BlockId, command.Start);
        }
        var start = command.Start;
        var end = command.End;
        if (start < 0 || end < start || end > block.Text.Length)
            return Invalid("Выделение больше не соответствует тексту.");
        if (command.Action is "InsertCitation" or "CreateSourceCitation")
            return InsertCitation(blocks, content, index, command);
        if (command.Action == "ToggleType")
        {
            command = command with
            {
                Action = "SetType",
                Type = block.Type == command.Type ? DocumentBlockType.Paragraph : command.Type
            };
        }
        switch (command.Action)
        {
            case "ReplaceText":
            case "DeleteBackward":
            case "DeleteForward":
                if (block.Table is not null || block.Image is not null) return Invalid("Выберите текстовый абзац.");
                if (start == end && command.Action == "DeleteBackward")
                {
                    if (start == 0) return Merge(blocks, content, index, backwards: true);
                    start = PreviousTextElement(block.Text, start);
                }
                if (start == end && command.Action == "DeleteForward")
                {
                    if (end == block.Text.Length) return Merge(blocks, content, index, backwards: false);
                    end = NextTextElement(block.Text, end);
                }
                var inserted = command.Action == "ReplaceText" ? command.Text ?? "" : "";
                inserted = inserted.Replace("\r\n", "\n").Replace('\r', '\n');
                var pieces = inserted.Split('\n');
                var replacement = Replace(block, start, end, pieces[0]);
                blocks[index] = replacement;
                var focus = replacement.BlockId;
                var offset = start + pieces[0].Length;
                for (var part = 1; part < pieces.Length; part++)
                {
                    var pair = Split(blocks[index], offset);
                    blocks[index] = pair.Left;
                    blocks.Insert(++index, Replace(pair.Right, 0, 0, pieces[part]));
                    focus = blocks[index].BlockId;
                    offset = pieces[part].Length;
                }
                return Finish(blocks, content, focus, offset);
            case "Split":
                if (block.Image is not null || block.Table is not null) return Invalid("Объект нельзя разделить как абзац.");
                if ((IsList(block) || block.Checked is not null) && string.IsNullOrWhiteSpace(block.Text))
                {
                    blocks[index] = AsParagraph(block);
                    break;
                }
                block = Replace(block, start, end, "");
                var split = Split(block, start);
                blocks[index] = split.Left;
                blocks.Insert(index + 1, split.Right);
                return Finish(blocks, content, split.Right.BlockId, 0);
            case "SetType":
                if (command.Type is null || !Enum.IsDefined(command.Type.Value)) return Invalid("Неизвестный тип абзаца.");
                blocks[index] = block with { Type = command.Type.Value, Formatting = null, DisplayNumber = null, Checked = null,
                    ListId = IsListType(command.Type.Value) ? block.ListId ?? Guid.CreateVersion7().ToString() : null,
                    ListLevel = IsListType(command.Type.Value) ? block.ListLevel ?? 1 : null,
                    ListStartAt = null };
                break;
            case "Indent":
            case "Outdent":
                if (!IsList(block)) return Invalid("Отступ уровня доступен для списков.");
                var level = block.ListLevel ?? 1;
                if (command.Action == "Indent")
                {
                    if (index == 0 || !IsList(blocks[index - 1]) || (blocks[index - 1].ListLevel ?? 1) < level)
                        return Invalid("Для подпункта нужен родительский пункт.");
                    level = Math.Min(9, level + 1);
                }
                else level = Math.Max(1, level - 1);
                var listId = block.ListId ?? (index > 0 ? blocks[index - 1].ListId : null) ?? Guid.CreateVersion7().ToString();
                var first = index;
                while (first > 0 && IsList(blocks[first - 1])) first--;
                var last = index;
                while (last + 1 < blocks.Count && IsList(blocks[last + 1])) last++;
                for (var item = first; item <= last; item++)
                    blocks[item] = blocks[item] with { ListId = listId, ListIncludeParentNumbers = true, DisplayNumber = null };
                blocks[index] = blocks[index] with { ListLevel = level, Formatting = null };
                break;
            case "ToggleBold":
            case "SetLink":
                if (command.Action == "SetLink" && !SafeLink(command.Link)) return Invalid("Недопустимый адрес ссылки.");
                if (command.Action == "SetLink" && command.Text is { Length: > 0 } search)
                {
                    start = block.Text.IndexOf(search, StringComparison.Ordinal);
                    if (start < 0) return Invalid("Текст ссылки не найден.");
                    end = start + search.Length;
                }
                else if (start == end) { start = 0; end = block.Text.Length; }
                var selected = SliceRuns(block, start, end);
                var bold = !selected.All(run => run.Bold ?? block.Formatting?.Bold ?? false);
                blocks[index] = block with { Runs = SliceRuns(block, 0, start)
                    .Concat(selected.Select(run => command.Action == "SetLink" ? run with { Link = command.Link } : run with { Bold = bold }))
                    .Concat(SliceRuns(block, end, block.Text.Length)).ToArray() };
                break;
            case "SetAlignment":
                if (command.Alignment is null || !Enum.IsDefined(command.Alignment.Value)) return Invalid("Недопустимое выравнивание.");
                blocks[index] = block with { Alignment = command.Alignment };
                break;
            case "SetBookmark":
                blocks[index] = block with { Bookmark = command.Bookmark };
                break;
            case "SetPageSetup":
                blocks[index] = block with { PageSetup = command.PageSetup };
                break;
            case "SetListLevel":
                blocks[index] = block with { ListLevel = command.ListLevel };
                break;
            case "RestartList":
                blocks[index] = block with { ListStartAt = command.ListStartAt };
                break;
            case "ToggleChecklist":
                if (block.Table is not null || block.Image is not null) return Invalid("Выберите текстовый абзац.");
                blocks[index] = AsParagraph(block) with { Formatting = block.Formatting, Checked = block.Checked is null ? false : null };
                break;
            case "ToggleChecked":
                if (block.Checked is null) return Invalid("Выберите пункт контрольного списка.");
                blocks[index] = block with { Checked = !block.Checked.Value };
                break;
            case "SetCaption":
                blocks[index] = block with { Caption = command.Caption };
                break;
            case "SetImageAlt":
                if (block.Image is null) return Invalid("Выберите изображение.");
                blocks[index] = block with { Image = block.Image with { AltText = command.Text ?? "" } };
                break;
            case "ResizeImage":
                if (block.Image is null || command.WidthMm is null or < 1 or > 500) return Invalid("Недопустимая ширина изображения.");
                blocks[index] = block with { Image = block.Image with
                {
                    WidthMm = command.WidthMm.Value,
                    HeightMm = block.Image.HeightMm * command.WidthMm.Value / block.Image.WidthMm
                } };
                break;
            case "Remove":
                blocks.RemoveAt(index);
                if (blocks.Count == 0) blocks.Add(new DocumentBlock { BlockId = Guid.CreateVersion7(), Type = DocumentBlockType.Paragraph, Text = "" });
                return Finish(blocks, content, blocks[Math.Min(index, blocks.Count - 1)].BlockId, 0);
            default: return Invalid("Неизвестная команда редактора.");
        }
        return Finish(blocks, content, block.BlockId, command.Start);
    }

    private static ErrorOr<DocumentImage?> ReadImage(EditDocumentRequest command)
    {
        byte[] bytes;
        try { bytes = Convert.FromBase64String(command.ImageDataBase64 ?? ""); }
        catch (FormatException) { return Invalid("Повреждённое изображение."); }
        var width = 0;
        var height = 0;
        if (command.ContentType == "image/png" && bytes.Length >= 24
            && bytes.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }))
        {
            width = BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(16, 4));
            height = BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(20, 4));
        }
        else if (command.ContentType == "image/jpeg" && bytes.Length >= 4 && bytes[0] == 255 && bytes[1] == 216)
        {
            var at = 2;
            while (at + 8 < bytes.Length)
            {
                if (bytes[at++] != 255) break;
                var marker = bytes[at++];
                if (marker == 255) { at--; continue; }
                if (marker is 0xD8 or 0xD9 or >= 0xD0 and <= 0xD7) continue;
                var length = BinaryPrimitives.ReadUInt16BigEndian(bytes.AsSpan(at, 2));
                if (length < 2 || at + length > bytes.Length) break;
                if (marker is >= 0xC0 and <= 0xC3 or >= 0xC5 and <= 0xC7 or >= 0xC9 and <= 0xCB or >= 0xCD and <= 0xCF)
                {
                    height = BinaryPrimitives.ReadUInt16BigEndian(bytes.AsSpan(at + 3, 2));
                    width = BinaryPrimitives.ReadUInt16BigEndian(bytes.AsSpan(at + 5, 2));
                    break;
                }
                at += length;
            }
        }
        if (width <= 0 || height <= 0) return Invalid("Выберите корректный PNG или JPEG.");
        var scale = Math.Min(1m, Math.Min(160m / width, 210m / height));
        return new DocumentImage
        {
            ContentType = command.ContentType!, DataBase64 = command.ImageDataBase64!,
            AltText = command.Text ?? "", WidthMm = Math.Max(1, width * scale), HeightMm = Math.Max(1, height * scale)
        };
    }

    private static Error Invalid(string message) => Error.Validation("Documents.Edit", message);
    private static Result Finish(List<DocumentBlock> blocks, DocumentContent content, Guid? id, int offset) =>
        new(content with { Blocks = SynchronizeBibliography(blocks) }, id, offset);
    private static bool IsListType(DocumentBlockType type) => type is DocumentBlockType.NumberedList
        or DocumentBlockType.LetteredList or DocumentBlockType.UnorderedList or DocumentBlockType.BibliographyItem;
    private static bool IsList(DocumentBlock block) => IsListType(block.Type);
    private static bool SafeLink(string? link) => link is null || link.StartsWith('#')
        || Uri.TryCreate(link, UriKind.Absolute, out var uri) && uri.Scheme is "https" or "http" or "mailto";
    private static DocumentBlock AsParagraph(DocumentBlock block) => block with
    {
        Type = DocumentBlockType.Paragraph, Formatting = null, ListId = null, ListLevel = null,
        ListStartAt = null, ListIncludeParentNumbers = null, DisplayNumber = null, Checked = null
    };
    public static DocumentTextRun[] SliceRuns(DocumentBlock block, int start, int end)
    {
        var runs = block.Runs ?? [new DocumentTextRun { Text = block.Text }];
        var result = new List<DocumentTextRun>();
        var position = 0;
        foreach (var run in runs)
        {
            var from = Math.Max(0, start - position);
            var to = Math.Min(run.Text.Length, end - position);
            if (to > from) result.Add(run with { Text = run.Text[from..to] });
            position += run.Text.Length;
        }
        return result.ToArray();
    }
    private static DocumentBlock Replace(DocumentBlock block, int start, int end, string text)
    {
        var before = SliceRuns(block, 0, start);
        var after = SliceRuns(block, end, block.Text.Length);
        var inherited = before.LastOrDefault() ?? after.FirstOrDefault() ?? new DocumentTextRun { Text = "", Formatting = block.Formatting };
        if (start == end && inherited.Link?.StartsWith("#source_", StringComparison.Ordinal) == true
            && after.FirstOrDefault()?.Link != inherited.Link)
            inherited = inherited with { Link = null };
        var middle = text.Length == 0 ? Array.Empty<DocumentTextRun>() : [inherited with { Text = text }];
        return block with { Text = block.Text[..start] + text + block.Text[end..], Runs = before.Concat(middle).Concat(after).ToArray() };
    }
    private static (DocumentBlock Left, DocumentBlock Right) Split(DocumentBlock block, int offset) =>
        (block with { Text = block.Text[..offset], Runs = SliceRuns(block, 0, offset) },
         block with { BlockId = Guid.CreateVersion7(), SourceId = null, FormattingSourceId = block.FormattingSourceId ?? block.SourceId,
             Type = IsList(block) ? block.Type : DocumentBlockType.Paragraph,
             Text = block.Text[offset..], Runs = SliceRuns(block, offset, block.Text.Length),
             Bookmark = null, SourceBookmarks = [], PageSetup = null, PageBreakAfter = false, ListStartAt = null,
             Checked = block.Checked is null ? null : false });
    private static ErrorOr<Result> Merge(List<DocumentBlock> blocks, DocumentContent content, int index, bool backwards)
    {
        var current = blocks[index];
        if (backwards && current.Type != DocumentBlockType.Paragraph)
        {
            blocks[index] = AsParagraph(current);
            return Finish(blocks, content, current.BlockId, 0);
        }
        var first = backwards ? index - 1 : index;
        if (first < 0 || first + 1 >= blocks.Count) return Finish(blocks, content, current.BlockId, 0);
        var left = blocks[first];
        var right = blocks[first + 1];
        if (left.IsReadOnly || right.IsReadOnly || left.Table is not null || right.Table is not null
            || left.Image is not null || right.Image is not null)
            return Invalid("Нельзя объединить текст и сложный объект.");
        blocks[first] = left with { Text = left.Text + right.Text,
            Runs = SliceRuns(left, 0, left.Text.Length).Concat(SliceRuns(right, 0, right.Text.Length)).ToArray() };
        blocks.RemoveAt(first + 1);
        return Finish(blocks, content, left.BlockId, left.Text.Length);
    }
    private static int PreviousTextElement(string text, int offset) =>
        StringInfo.ParseCombiningCharacters(text).LastOrDefault(value => value < offset);
    private static int NextTextElement(string text, int offset) =>
        StringInfo.ParseCombiningCharacters(text).FirstOrDefault(value => value > offset, text.Length);
}
