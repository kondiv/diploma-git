using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Application.Contracts.Documents.Requests;
using DiplomaGit.Application.Contracts.Documents.Responses;
using ErrorOr;

namespace DiplomaGit.Application.Documents;

public static partial class DocumentEditEngine
{
    public static IReadOnlyList<EditorBibliographySource> Sources(DocumentContent content) => content.Blocks
        .Where(block => block.Type == DocumentBlockType.BibliographyItem && block.BlockId.HasValue)
        .Select((block, index) => new EditorBibliographySource(block.BlockId!.Value, block.Text, index + 1,
            block.Bookmark ?? "source_" + block.BlockId.Value.ToString("N"))).ToArray();

    private static ErrorOr<Result> InsertCitation(List<DocumentBlock> blocks, DocumentContent content,
        int index, EditDocumentRequest command)
    {
        var id = command.SourceBlockId;
        if (command.Action == "CreateSourceCitation")
        {
            if (string.IsNullOrWhiteSpace(command.Text)) return Invalid("Введите описание источника.");
            var source = new DocumentBlock
            {
                BlockId = Guid.CreateVersion7(), Type = DocumentBlockType.BibliographyItem, Text = command.Text.Trim()
            };
            var title = blocks.FindIndex(block => block.Text.Trim().ToUpperInvariant()
                is "СПИСОК ИСПОЛЬЗОВАННЫХ ИСТОЧНИКОВ" or "СПИСОК ИСТОЧНИКОВ" or "СПИСОК ЛИТЕРАТУРЫ");
            if (title < 0)
            {
                blocks.Add(new DocumentBlock { BlockId = Guid.CreateVersion7(), Type = DocumentBlockType.StructuralHeading,
                    Text = "СПИСОК ИСПОЛЬЗОВАННЫХ ИСТОЧНИКОВ" });
                blocks.Add(source);
            }
            else
            {
                var at = title + 1;
                while (at < blocks.Count && blocks[at].Type == DocumentBlockType.BibliographyItem) at++;
                if (at < blocks.Count && blocks[at].Type == DocumentBlockType.Paragraph && blocks[at].Text.Length == 0)
                    blocks.RemoveAt(at);
                blocks.Insert(at, source);
                if (at <= index) index++;
            }
            id = source.BlockId;
        }
        blocks = SynchronizeBibliography(blocks);
        var target = Sources(content with { Blocks = blocks }).FirstOrDefault(source => source.Id == id);
        if (target is null) return Invalid("Источник больше не существует.");
        var block = blocks[index];
        var offset = command.Start;
        if (offset >= block.Text.Length || block.Text[offset] != '[') return Invalid("Позиция ссылки устарела.");
        var citation = $"[{target.Number}]";
        var prefix = SliceRuns(block, 0, offset);
        var suffix = SliceRuns(block, offset + 1, block.Text.Length);
        var middle = new DocumentTextRun { Text = citation, Link = "#" + target.Bookmark,
            Bold = prefix.LastOrDefault()?.Bold };
        var runs = prefix.Append(middle).Concat(suffix).ToArray();
        blocks[index] = block with { Text = string.Concat(runs.Select(run => run.Text)), Runs = runs };
        return Finish(blocks, content, block.BlockId, offset + citation.Length);
    }

    private static List<DocumentBlock> SynchronizeBibliography(List<DocumentBlock> blocks)
    {
        var sources = Sources(new DocumentContent { Blocks = blocks });
        if (sources.Count == 0 && !blocks.Any(block => block.Runs?.Any(run => run.Link?.StartsWith("#source_", StringComparison.Ordinal) == true) == true))
            return blocks;
        var byId = sources.ToDictionary(source => source.Id);
        var numbers = sources.ToDictionary(source => "#" + source.Bookmark, source => source.Number);
        return blocks.Select(block =>
        {
            if (block.BlockId is { } id && byId.TryGetValue(id, out var source))
                block = block with { Bookmark = source.Bookmark, ListId = "bibliography", ListLevel = 1,
                    ListStartAt = source.Number == 1 ? 1 : null };
            if (block.Runs is null) return block;
            var runs = new List<DocumentTextRun>();
            foreach (var run in block.Runs)
            {
                var closing = run.Text.IndexOf(']');
                if (run.Link is not null && numbers.TryGetValue(run.Link, out var number)
                    && run.Text.StartsWith('[') && closing > 0)
                {
                    runs.Add(run with { Text = $"[{number}]" });
                    if (closing + 1 < run.Text.Length) runs.Add(run with { Text = run.Text[(closing + 1)..], Link = null });
                }
                else if (run.Link?.StartsWith("#source_", StringComparison.Ordinal) == true && !numbers.ContainsKey(run.Link))
                    runs.Add(run with { Link = null });
                else runs.Add(run);
            }
            return block with { Text = string.Concat(runs.Select(run => run.Text)), Runs = runs };
        }).ToList();
    }
}
