// Обновляет поддерживаемые блоки внутри исходного DOCX, сохраняя его оформление и сложные объекты.
using System.Xml.Linq;
using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Domain.Documents;

namespace DiplomaGit.Infrastructure.Documents;

internal static partial class ImportedDocx
{
    internal static byte[] Update(byte[] original, DocumentContent content)
    {
        using var package = new ImportedDocxPackage(original);
        if (!package.IsImported)
            throw new InvalidDataException("Не импортированный DOCX.");
        var originalContent = Read(package);
        var previous = originalContent.Blocks.ToDictionary(block => block.SourceId!);
        var blocks = content.Blocks.ToArray();
        var elements = package.Body.Elements().Where(element => element.Attribute(Dg + "id") is not null)
            .ToDictionary(element => (string)element.Attribute(Dg + "id")!);
        var seen = new HashSet<string>();
        var result = new List<XElement>();
        foreach (var block in content.Blocks)
        {
            if (block.SourceId is not null)
            {
                if (!seen.Add(block.SourceId) || !elements.TryGetValue(block.SourceId, out var element))
                    throw new InvalidDataException("Некорректный идентификатор блока.");
                var old = previous[block.SourceId];
                if (old.IsReadOnly)
                {
                    EnsureReadOnlyBlockUnchanged(old, block);
                }
                else if ((string?)element.Attribute(Dg + "editableObject") == "1")
                {
                    var objectChanged = !EquivalentImages(old.Image, block.Image)
                        || System.Text.Json.JsonSerializer.Serialize(old.Table) != System.Text.Json.JsonSerializer.Serialize(block.Table)
                        || old.Caption != block.Caption || old.CaptionPrefix != block.CaptionPrefix;
                    if (objectChanged)
                    {
                        element = package.CreateObject(block, blocks, Array.IndexOf(blocks, block), originalContent.ImportedStyle!);
                        element.SetAttributeValue(Dg + "id", block.SourceId);
                    }
                }
                else if (element.Name == W + "tbl")
                    UpdateTable(package, element, old, block);
                else
                    UpdateParagraph(package, element, old, block);
                WordDocumentFormatting.ApplyManualAlignment(element, block);
                if (element.Name == W + "tbl")
                {
                    foreach (var paragraph in element.Descendants(W + "p"))
                        WordDocumentFormatting.ApplyManualAlignment(paragraph, block);
                }
                else if (element.Name == W + "p")
                    WordDocumentFormatting.ApplyChecklist(element, block);
                if (block.BlockId is { } blockId)
                    element.SetAttributeValue(XName.Get("id", "urn:diplomagit:block:v1"), blockId.ToString("N"));
                result.Add(element);
            }
            else
            {
                var added = block.Image is not null || block.Table is not null
                    ? package.CreateObject(block, blocks, Array.IndexOf(blocks, block), originalContent.ImportedStyle!)
                    : CreateImportedParagraph(package, block, elements, previous);
                if (block.BlockId is { } blockId)
                    added.SetAttributeValue(XName.Get("id", "urn:diplomagit:block:v1"), blockId.ToString("N"));
                result.Add(added);
            }
        }
        // Удаление защищённого блока может повредить границы секций или ссылки.
        if (previous.Values.Any(block => (block.IsReadOnly || block.SourceBookmarks.Count > 0) && !seen.Contains(block.SourceId!)))
            throw new InvalidDataException("Удаление сложного объекта не поддерживается.");
        var section = package.Body.Element(W + "sectPr");
        package.Body.ReplaceNodes(result.Append(section).Where(element => element is not null));
        var updated = Read(package);
        var layout = new ServerDocumentPaginator().Calculate(updated, updated.ImportedStyle!);
        WordDocumentFormatting.MaterializeTableContinuations(package.Document, updated, layout);
        return package.Save();
    }

    private static void EnsureReadOnlyBlockUnchanged(DocumentBlock previous, DocumentBlock updated)
    {
        var contentChanged = updated.Text != previous.Text
            || updated.Type != previous.Type
            || !EquivalentImages(updated.Image, previous.Image)
            || !EquivalentTables(updated.Table, previous.Table);
        var captionChanged = updated.Caption != previous.Caption
            || updated.CaptionPrefix != previous.CaptionPrefix;

        if (contentChanged || captionChanged)
        {
            throw new InvalidDataException("Сложный объект доступен только для чтения.");
        }
    }

    private static bool EquivalentImages(DocumentImage? first, DocumentImage? second) =>
        first is null || second is null ? first is null && second is null
        : first.DataBase64 == second.DataBase64 && first.ContentType == second.ContentType
          && first.AltText == second.AltText
          && decimal.Round(first.WidthMm, 4) == decimal.Round(second.WidthMm, 4)
          && decimal.Round(first.HeightMm, 4) == decimal.Round(second.HeightMm, 4);

    private static XElement CreateImportedParagraph(
        ImportedDocxPackage package,
        DocumentBlock block,
        Dictionary<string, XElement> elements,
        Dictionary<string, DocumentBlock> previous)
    {
        if (block.Table is not null || block.Image is not null
            || block.Type is DocumentBlockType.TableOfContents or DocumentBlockType.Footnote)
        {
            throw new InvalidDataException("Добавление сложного объекта в импортированный DOCX пока не поддерживается.");
        }

        var element = new XElement(W + "p", new XAttribute(Dg + "id", Guid.NewGuid().ToString("N")));
        XElement? template = null;
        if (block.FormattingSourceId is not null)
        {
            elements.TryGetValue(block.FormattingSourceId, out template);
        }

        if (template?.Name == W + "p" && template.Element(W + "pPr") is { } properties)
        {
            var inherited = new XElement(properties);
            inherited.Element(W + "sectPr")?.Remove();
            inherited.Element(W + "pageBreakBefore")?.Remove();
            element.Add(inherited);
        }
        else if (block.Formatting is not null)
        {
            WordDocumentFormatting.ApplyImportedParagraph(element, block.Formatting);
        }

        var templateRuns = template?.Descendants(W + "r").ToArray() ?? [];
        WriteRuns(package, element, block, templateRuns);
        if (block.Text.Length == 0 && !element.Elements(W + "r").Any())
        {
            var inherited = block.Runs?.LastOrDefault() ?? new DocumentTextRun
            {
                Text = "", Formatting = block.Formatting
            };
            var run = CreateFormattedRun(inherited, null);
            run.Add(new XElement(W + "t", ""));
            element.Add(run);
        }

        if (template is null
            || !previous.TryGetValue(block.FormattingSourceId!, out var templateBlock)
            || templateBlock.Type != block.Type)
        {
            ApplyBlockType(element, block);
        }

        WordDocumentFormatting.ApplyManualAlignment(element, block);
        WordDocumentFormatting.ApplyChecklist(element, block);
        return element;
    }

    private static void UpdateParagraph(ImportedDocxPackage package, XElement paragraph, DocumentBlock old, DocumentBlock block)
    {
        if (block.Runs is null && old.Runs is not null && old.Text != block.Text)
            block = block with
            {
                Runs = RetainRuns(old.Runs, old.Text, block.Text)
            };
        var oldRuns = paragraph.Descendants(W + "r").ToArray();
        if (old.Text != block.Text || !EquivalentRuns(old.Runs, block.Runs))
        {
            paragraph.Elements().Where(element => element.Name != W + "pPr"
                && element.Name != W + "bookmarkStart" && element.Name != W + "bookmarkEnd").Remove();
            WriteRuns(package, paragraph, block, oldRuns);
        }
        if (old.Type != block.Type)
            ApplyBlockType(paragraph, block);
    }

    private static bool EquivalentRuns(IReadOnlyCollection<DocumentTextRun>? first, IReadOnlyCollection<DocumentTextRun>? second) =>
        first is null && second is null || first is not null && second is not null
        && first.Select(run => (run.Text, run.Bold, run.Link, run.SourceRunId))
            .SequenceEqual(second.Select(run => (run.Text, run.Bold, run.Link, run.SourceRunId)));

    private static bool EquivalentTables(DocumentTable? first, DocumentTable? second)
    {
        if (first is null || second is null)
        {
            return first is null && second is null;
        }

        if (first.HeaderRow != second.HeaderRow || first.Rows.Count != second.Rows.Count)
        {
            return false;
        }

        return first.Rows
            .Select((row, index) => row.SequenceEqual(second.Rows[index]))
            .All(equal => equal);
    }

    private static List<DocumentTextRun> RetainRuns(IReadOnlyCollection<DocumentTextRun> runs, string previous, string updated)
    {
        var prefix = 0;
        while (prefix < previous.Length && prefix < updated.Length && previous[prefix] == updated[prefix])
            prefix++;
        var suffix = 0;
        while (suffix < previous.Length - prefix && suffix < updated.Length - prefix
            && previous[previous.Length - 1 - suffix] == updated[updated.Length - 1 - suffix])
            suffix++;
        var inserted = updated[prefix..(updated.Length - suffix)];
        var result = new List<DocumentTextRun>();
        var offset = 0;
        var added = false;
        foreach (var run in runs)
        {
            var end = offset + run.Text.Length;
            var before = run.Text[..Math.Clamp(prefix - offset, 0, run.Text.Length)];
            if (before.Length > 0)
                result.Add(run with
                {
                    Text = before
                });
            if (!added && end >= prefix)
            {
                if (inserted.Length > 0)
                    result.Add(run with
                    {
                        Text = inserted
                    });
                added = true;
            }
            var after = run.Text[Math.Clamp(previous.Length - suffix - offset, 0, run.Text.Length)..];
            if (after.Length > 0)
                result.Add(run with
                {
                    Text = after
                });
            offset = end;
        }
        if (!added && inserted.Length > 0)
            result.Add(new DocumentTextRun { Text = inserted });
        return result;
    }

    private static void WriteRuns(
        ImportedDocxPackage package,
        XElement paragraph,
        DocumentBlock block,
        XElement[] oldRuns)
    {
        var runs = block.Runs ?? [new DocumentTextRun { Text = block.Text }];
        var combinedText = string.Concat(runs.Select(run => run.Text));
        if (combinedText != block.Text)
        {
            throw new InvalidDataException("Текст фрагментов не совпадает.");
        }

        foreach (var source in runs)
        {
            var original = FindOriginalRun(source, oldRuns);
            var run = CreateFormattedRun(source, original);
            WriteRunText(run, source.Text);
            AppendRunWithLink(package, paragraph, run, source.Link);
        }
    }

    private static XElement? FindOriginalRun(DocumentTextRun source, XElement[] oldRuns)
    {
        if (source.SourceRunId is { } index && index >= 0 && index < oldRuns.Length)
        {
            return oldRuns[index];
        }

        return oldRuns.FirstOrDefault();
    }

    private static XElement CreateFormattedRun(DocumentTextRun source, XElement? original)
    {
        var run = new XElement(W + "r");
        if (original?.Element(W + "rPr") is { } originalProperties)
        {
            run.Add(new XElement(originalProperties));
        }
        else if (source.Formatting is not null)
        {
            WordDocumentFormatting.ApplyImportedRun(run, source.Formatting);
        }

        if (source.Bold is { } bold)
        {
            var properties = run.Element(W + "rPr");
            if (properties is null)
            {
                properties = new XElement(W + "rPr");
                run.AddFirst(properties);
            }

            properties.Element(W + "b")?.Remove();
            properties.Add(new XElement(W + "b", new XAttribute(W + "val", bold ? "1" : "0")));
        }

        if (run.Element(W + "rPr") is { } runProperties)
        {
            WordDocumentFormatting.NormalizeImportedProperties(runProperties);
        }

        return run;
    }

    private static void WriteRunText(XElement run, string text)
    {
        var lines = text.Split('\n');
        for (var lineIndex = 0; lineIndex < lines.Length; lineIndex++)
        {
            if (lineIndex > 0)
            {
                run.Add(new XElement(W + "br"));
            }

            var pieces = lines[lineIndex].Split('\t');
            for (var pieceIndex = 0; pieceIndex < pieces.Length; pieceIndex++)
            {
                if (pieceIndex > 0)
                {
                    run.Add(new XElement(W + "tab"));
                }

                run.Add(new XElement(
                    W + "t",
                    new XAttribute(XNamespace.Xml + "space", "preserve"),
                    pieces[pieceIndex]));
            }
        }
    }

    private static void AppendRunWithLink(
        ImportedDocxPackage package,
        XElement paragraph,
        XElement run,
        string? link)
    {
        if (link?.StartsWith('#') == true)
        {
            paragraph.Add(new XElement(
                W + "hyperlink",
                new XAttribute(W + "anchor", link[1..]),
                run));
        }
        else if (SafeLink(link))
        {
            paragraph.Add(new XElement(
                W + "hyperlink",
                new XAttribute(R + "id", package.HyperlinkId(link!)),
                run));
        }
        else
        {
            paragraph.Add(run);
        }
    }

    private static void ApplyBlockType(XElement paragraph, DocumentBlock block)
    {
        var properties = paragraph.Element(W + "pPr");
        if (properties is null)
        {
            properties = new XElement(W + "pPr");
            paragraph.AddFirst(properties);
        }
        properties.Element(W + "outlineLvl")?.Remove();
        if (block.Type.ToString().StartsWith("Heading", StringComparison.Ordinal)
            && int.TryParse(block.Type.ToString()[7..], out var level))
            properties.Add(new XElement(W + "outlineLvl", new XAttribute(W + "val", level - 1)));
        else if (block.Type == DocumentBlockType.Paragraph)
        {
            properties.Element(W + "numPr")?.Remove();
            properties.Element(W + "pStyle")?.Remove();
        }
        if (block.Type == DocumentBlockType.PageBreak)
            paragraph.Add(new XElement(W + "r", new XElement(W + "br", new XAttribute(W + "type", "page"))));
    }

    private static void UpdateTable(ImportedDocxPackage package, XElement table, DocumentBlock old, DocumentBlock block)
    {
        if (block.Table is null || old.Table is null || block.Table.Rows.Count != old.Table.Rows.Count
            || block.Table.Rows.Where((row, index) => row.Count != old.Table.Rows[index].Count).Any())
            throw new InvalidDataException("Изменение структуры импортированной таблицы пока не поддерживается.");
        if (block.Table.CellContents?.SelectMany(row => row)
            .Any(cell => cell.NestedTable is not null || cell.Images.Count > 0) == true)
        {
            throw new InvalidDataException("Вложенные таблицы и рисунки нельзя добавлять в импортированную таблицу.");
        }
        var rows = table.Elements(W + "tr").ToArray();
        var resolver = new ImportedDocxStyles(package.ReadRelated("styles"), package.ReadRelated("theme"));
        var relationships = package.DocumentRelationships();
        for (var rowIndex = 0; rowIndex < rows.Length; rowIndex++)
        {
            var cells = rows[rowIndex].Elements(W + "tc").ToArray();
            for (var column = 0; column < cells.Length; column++)
            {
                var value = block.Table.Rows[rowIndex][column];
                if (value == old.Table.Rows[rowIndex][column])
                    continue;
                var paragraphs = cells[column].Elements(W + "p").ToArray();
                var values = paragraphs.Length == 1 ? [value] : value.Split('\n');
                if (values.Length != paragraphs.Length)
                    throw new InvalidDataException("Сохраните число абзацев в ячейке импортированной таблицы.");
                for (var index = 0; index < paragraphs.Length; index++)
                {
                    var previous = ReadParagraph(paragraphs[index], resolver, relationships, null);
                    UpdateParagraph(package, paragraphs[index], previous, previous with
                    {
                        Text = values[index],
                        Runs = null
                    });
                }
            }
        }
    }
}
