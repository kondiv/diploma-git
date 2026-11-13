using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Application.Contracts.Documents.Requests;
using DiplomaGit.Application.Documents;
using DiplomaGit.Domain.Documents;
using DiplomaGit.Infrastructure.Documents;
using Xunit;

namespace DiplomaGit.UnitTests.Application.Documents;

public sealed class DocumentEditEngineTests
{
    [Fact]
    public void ChecklistContinuesUncheckedAndEmptyItemEndsItWithoutLosingImportedFont()
    {
        var paragraph = new DocumentBlock { BlockId = Guid.CreateVersion7(), Type = DocumentBlockType.Paragraph,
            Text = "Пункт", Formatting = ParagraphStyleDefinition.Body() with { FontFamily = "Arial", FontSizePt = 12 } };
        var content = new DocumentContent { Blocks = [paragraph] };
        var command = new EditDocumentRequest { ExpectedCommitSha = "test", BlockId = paragraph.BlockId, Action = "ToggleChecklist" };
        var checkedList = DocumentEditEngine.Apply(content, command).Value.Content;
        Assert.False(checkedList.Blocks.First().Checked);
        Assert.Equal(paragraph.Formatting, checkedList.Blocks.First().Formatting);
        var marked = DocumentEditEngine.Apply(checkedList, command with { Action = "ToggleChecked" }).Value.Content;
        var split = DocumentEditEngine.Apply(marked, command with { Action = "Split", Start = 5, End = 5 }).Value;
        Assert.True(split.Content.Blocks.First().Checked);
        Assert.False(split.Content.Blocks.Last().Checked);
        var exited = DocumentEditEngine.Apply(split.Content, command with
        {
            Action = "Split", BlockId = split.FocusBlockId
        }).Value.Content;
        Assert.Null(exited.Blocks.Last().Checked);
    }

    [Fact]
    public void ClientInlineSnapshotReplacesOnlyTextAndRunsAndPreservesStructure()
    {
        var block = Text("До") with { SourceId = "original", ListId = "list", ListLevel = 2 };
        var result = Apply([block], Command("SetInlineContent", block, 5) with
        {
            Text = "После", Runs = [new DocumentTextRun { Text = "После", Bold = true, Link = "https://example.org" }]
        });
        var updated = result.Content.Blocks.Single();
        Assert.Equal("После", updated.Text);
        Assert.True(updated.Runs!.Single().Bold);
        Assert.Equal("original", updated.SourceId);
        Assert.Equal("list", updated.ListId);
        Assert.Equal(2, updated.ListLevel);
        Assert.True(DocumentEditEngine.Apply(new DocumentContent { Blocks = [block] },
            Command("SetInlineContent", block) with { Text = "Другое", Runs = [] }).IsError);
    }

    [Fact]
    public void ReplacementPreservesUnchangedLinksAndFormatting()
    {
        var block = Text("До ссылка после") with { Runs = [
            new DocumentTextRun { Text = "До ", Link = "https://before.example", Bold = false },
            new DocumentTextRun { Text = "ссылка", Link = "https://target.example", Bold = true },
            new DocumentTextRun { Text = " после", Link = null }
        ] };
        var result = Apply([block], new EditDocumentRequest { Action = "ReplaceText", ExpectedCommitSha = "test",
            BlockId = block.BlockId, Start = 5, End = 7, Text = "XX" });
        var changed = Assert.Single(result.Content.Blocks);
        Assert.Equal("До ссXXка после", changed.Text);
        Assert.Equal(changed.Text, string.Concat(changed.Runs!.Select(run => run.Text)));
        Assert.Contains(changed.Runs!, run => run.Text == "XX" && run.Bold == true && run.Link == "https://target.example");
        Assert.Equal(block.SourceId, changed.SourceId);
    }

    [Fact]
    public void SplittingListRetainsLevelAndParentSchemeAndAllocatesServerIdentity()
    {
        var block = Text("ПервыйВторой", DocumentBlockType.NumberedList) with
        { ListId = "list", ListLevel = 2, ListIncludeParentNumbers = true, Bookmark = "first", ListStartAt = 4 };
        var result = Apply([block], Command("Split", block, 6));
        var pair = result.Content.Blocks.ToArray();
        Assert.Equal(["Первый", "Второй"], pair.Select(value => value.Text));
        Assert.All(pair, value => Assert.Equal(2, value.ListLevel));
        Assert.Equal(block.BlockId, pair[0].BlockId);
        Assert.NotEqual(block.BlockId, pair[1].BlockId);
        Assert.Null(pair[1].Bookmark);
        Assert.Null(pair[1].ListStartAt);
    }

    [Fact]
    public void MultilinePasteSplitsOnServerAndPreservesTrailingText()
    {
        var block = Text("ДоПосле");
        var result = Apply([block], Command("ReplaceText", block, 2) with { Text = " A\r\nB\nC" });
        Assert.Equal(["До A", "B", "CПосле"], result.Content.Blocks.Select(value => value.Text));
        Assert.Equal(1, result.FocusOffset);
    }

    [Fact]
    public void BackspaceDeletesAnEntireUnicodeTextElement()
    {
        var block = Text("А👩‍💻Б");
        var result = Apply([block], Command("DeleteBackward", block, block.Text.Length - 1));
        Assert.Equal("АБ", Assert.Single(result.Content.Blocks).Text);
    }

    [Fact]
    public void TabCreatesHierarchicalNumbersOnServerAndRetainsParentContinuation()
    {
        var one = Text("Родитель", DocumentBlockType.NumberedList) with { ListId = "list", ListLevel = 1 };
        var child = Text("Подпункт", DocumentBlockType.NumberedList) with { ListId = "list", ListLevel = 1 };
        var next = Text("Следующий", DocumentBlockType.NumberedList) with { ListId = "list", ListLevel = 1 };
        var result = Apply([one, child, next], Command("Indent", child));
        var layout = new ServerDocumentPaginator().Calculate(result.Content, DocumentStyleDefinition.Gost7322017());
        Assert.Equal(["1.", "1.1.", "2."], layout.Blocks.Select(value => value.Marker));
    }

    [Fact]
    public void FirstListItemCannotBeIndentedWithoutParent()
    {
        var block = Text("Один", DocumentBlockType.NumberedList) with { ListLevel = 1 };
        Assert.True(DocumentEditEngine.Apply(new DocumentContent { Blocks = [block] }, Command("Indent", block)).IsError);
    }

    [Fact]
    public void EditingCellPreservesEmbeddedObjectsAndCellFormatting()
    {
        var nested = new DocumentTable { Rows = [new[] { "Вложенная" }] };
        var block = Text("", DocumentBlockType.Table) with { Table = new DocumentTable
        {
            Rows = [new[] { "Начало конец" }],
            CellContents = [new[] { new DocumentTableCellContent { NestedTable = nested } }],
            CellFormatting = [new[] { ParagraphStyleDefinition.Body() with { Bold = true } }]
        } };
        var result = Apply([block], Command("ReplaceCellText", block, 6) with { Text = " середина" });
        var table = Assert.Single(result.Content.Blocks).Table!;
        Assert.Equal("Начало середина конец", table.Rows[0][0]);
        Assert.Same(nested, table.CellContents![0][0].NestedTable);
        Assert.True(table.CellFormatting![0][0].Bold);
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(3, 2)]
    [InlineData(0, 100)]
    public void InvalidSelectionsAreRejectedWithoutMutatingContent(int start, int end)
    {
        var block = Text("Текст");
        var content = new DocumentContent { Blocks = [block] };
        var result = DocumentEditEngine.Apply(content, Command("ReplaceText", block, start) with { End = end, Text = "x" });
        Assert.True(result.IsError);
        Assert.Equal("Текст", Assert.Single(content.Blocks).Text);
    }

    [Fact]
    public void ReadOnlyImportedBlocksCannotBeChanged()
    {
        var block = Text("Сложное поле") with { IsReadOnly = true, SourceId = "source" };
        Assert.True(DocumentEditEngine.Apply(new DocumentContent { Blocks = [block] }, Command("Remove", block)).IsError);
    }

    [Fact]
    public void HtmlProjectionEscapesDocumentContentAndRejectsScriptLinks()
    {
        var block = Text("<script>alert(1)</script>") with
        { Runs = [new DocumentTextRun { Text = "<script>alert(1)</script>", Link = "javascript:alert(1)" }] };
        var content = new DocumentContent { Blocks = [block] };
        var html = DocumentEditorProjection.Render(content,
            new ServerDocumentPaginator().Calculate(content, DocumentStyleDefinition.Gost7322017()));
        Assert.DoesNotContain("<script", html);
        Assert.DoesNotContain("javascript:", html);
        Assert.Contains("&lt;script&gt;", html);
        Assert.Contains("data-document-text", html);
    }

    [Fact]
    public void CenterAlignmentIsResolvedOnServerWithoutFirstLineIndent()
    {
        var block = Text("Короткий текст");
        var result = Apply([block], Command("SetAlignment", block) with { Alignment = TextAlignment.Center });
        var layout = new ServerDocumentPaginator().Calculate(result.Content, DocumentStyleDefinition.Gost7322017());
        Assert.Equal(0, layout.Blocks[0].Paragraph!.FirstLineIndentMm);
        var html = DocumentEditorProjection.Render(result.Content, layout);
        Assert.Contains("text-align:center", html);
        Assert.Contains("text-indent:0mm", html);
    }

    [Fact]
    public void ReplacingSelectionAcrossParagraphsPreservesBothUnselectedEnds()
    {
        var first = Text("Начало выбранное");
        var second = Text("тоже выбранное конец");
        var result = Apply([first, second], Command("ReplaceText", first, 6) with
        {
            EndBlockId = second.BlockId, End = 14, Text = " середина"
        });
        Assert.Equal("Начало середина конец", Assert.Single(result.Content.Blocks).Text);
    }

    [Fact]
    public void CreatingCitationAndTypingAfterItDoNotExtendTheSourceHyperlink()
    {
        var block = Text("Текст [");
        var cited = Apply([block], Command("CreateSourceCitation", block, 6) with { Text = "Автор. Книга. 2026." });
        var paragraph = cited.Content.Blocks.First();
        Assert.Equal("Текст [1]", paragraph.Text);
        var typed = DocumentEditEngine.Apply(cited.Content, Command("ReplaceText", paragraph, paragraph.Text.Length) with { Text = " после" });
        Assert.False(typed.IsError);
        Assert.Null(typed.Value.Content.Blocks.First().Runs!.Last().Link);
    }

    [Fact]
    public void AddingAColumnPreservesNestedContentAndResetsColumnGeometryOnServer()
    {
        var nested = new DocumentTable { Rows = [new[] { "Текст" }] };
        var block = Text("", DocumentBlockType.Table) with
        {
            Table = new DocumentTable { Rows = [new[] { "Первая" }], ColumnWidthsPercent = [100],
                CellContents = [new[] { new DocumentTableCellContent { NestedTable = nested } }] }
        };
        var changed = Apply([block], Command("AddTableColumn", block));
        var table = changed.Content.Blocks.Single().Table!;
        Assert.Equal(["Первая", ""], table.Rows[0]);
        Assert.Same(nested, table.CellContents![0][0].NestedTable);
        Assert.Null(table.ColumnWidthsPercent);
    }

    private static DocumentEditEngine.Result Apply(DocumentBlock[] blocks, EditDocumentRequest command)
    {
        var result = DocumentEditEngine.Apply(new DocumentContent { Blocks = blocks }, command);
        Assert.False(result.IsError, result.IsError ? result.FirstError.Description : "");
        return result.Value;
    }
    private static DocumentBlock Text(string text, DocumentBlockType type = DocumentBlockType.Paragraph) =>
        new() { BlockId = Guid.CreateVersion7(), Type = type, Text = text };
    private static EditDocumentRequest Command(string action, DocumentBlock block, int offset = 0) =>
        new() { Action = action, ExpectedCommitSha = "test", BlockId = block.BlockId, Start = offset, End = offset };
}
