// Проверяет серверную геометрию страниц, переносы таблиц и сохранение исходного текста при экспорте.
using System.IO.Compression;
using System.Text.Json;
using System.Xml.Linq;
using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Domain.Documents;
using DiplomaGit.Infrastructure.Documents;
using Xunit;

namespace DiplomaGit.UnitTests.Infrastructure.Documents;

public sealed class ServerDocumentPaginatorTests
{
    private readonly ServerDocumentPaginator paginator = new();
    private readonly OfficeImoDocumentContentCodec codec = new();

    [Theory]
    [InlineData(PageSize.A4, PageOrientation.Portrait, 210, 297)]
    [InlineData(PageSize.A4, PageOrientation.Landscape, 297, 210)]
    [InlineData(PageSize.A3, PageOrientation.Portrait, 297, 420)]
    public void PageSizeAndOrientationComeFromServerProfile(PageSize size, PageOrientation orientation, double width, double height)
    {
        var style = Profile(160, 297);
        style = style with { Layout = style.Layout with { Page = style.Layout.Page with
        {
            WidthMm = null, HeightMm = null, Size = size, Orientation = orientation
        } } };

        var layout = paginator.Calculate(Content(Text("Текст")), style);

        Assert.Equal(width, layout.PageWidthMm);
        Assert.Equal(height, layout.PageHeightMm);
        Assert.Equal(30, layout.MarginLeftMm);
    }

    [Fact]
    public void LongParagraphHasCompleteStableTextRangesInsideMargins()
    {
        var text = string.Concat(Enumerable.Repeat("Русский текст с пробелами и числами 12345. ", 200));
        var style = Profile(160, 110);
        var content = Content(Text(text));

        var first = paginator.Calculate(content, style);
        var second = paginator.Calculate(content, style);

        Assert.True(first.PageCount > 1);
        Assert.Equal(JsonSerializer.Serialize(first), JsonSerializer.Serialize(second));
        var lines = first.Blocks.Single().Lines;
        Assert.Equal(text, string.Concat(lines.Select(line => text.Substring(line.Offset, line.Length))));
        Assert.All(lines, line =>
        {
            Assert.True(line.TopMm >= first.MarginTopMm);
            Assert.True(line.TopMm + line.HeightMm <= first.PageHeightMm - first.MarginBottomMm + 0.01);
        });
    }

    [Fact]
    public void SmallTableWithCaptionMovesTogetherToNextPage()
    {
        var style = Profile(160, 110);
        var prefix = Text(string.Join('\n', Enumerable.Repeat("Первая страница", 7)));
        var table = Table(3) with { Caption = "Проверка переноса", CaptionPrefix = "Таблица 1" };

        var layout = paginator.Calculate(Content(prefix, table), style);
        var plan = layout.Blocks[1];

        Assert.True(plan.KeepTableTogether);
        Assert.True(plan.PageIndex > 0);
        Assert.All(plan.Rows, row => Assert.Equal(plan.PageIndex, row.PageIndex));
        Assert.Equal(3, plan.Rows.Count);
    }

    [Fact]
    public void SeparateImportedCaptionMovesWithWholeSmallTable()
    {
        var style = Profile(160, 110);
        var prefix = Text(string.Join('\n', Enumerable.Repeat("Первая страница", 7)));
        var caption = Text("Таблица 2.1 - Результаты") with { KeepWithNextBlock = true };
        var table = Table(3);

        var layout = paginator.Calculate(Content(prefix, caption, table), style);
        var captionPlan = layout.Blocks[1];
        var tablePlan = layout.Blocks[2];

        Assert.True(captionPlan.PageIndex > 0);
        Assert.Equal(captionPlan.PageIndex, tablePlan.PageIndex);
        Assert.All(tablePlan.Rows, row => Assert.Equal(tablePlan.PageIndex, row.PageIndex));
    }

    [Fact]
    public void LongTableBreaksBetweenRowsAndReservesRepeatedHeader()
    {
        var layout = paginator.Calculate(Content(Table(30)), Profile(160, 110));
        var plan = layout.Blocks.Single();

        Assert.False(plan.KeepTableTogether);
        Assert.True(layout.PageCount > 1);
        Assert.All(plan.Rows, row => Assert.True(row.TopMm + row.HeightMm <= layout.PageHeightMm - layout.MarginBottomMm + 0.01));
        Assert.Contains(plan.Rows, row => row.RepeatedHeaderTopMm.HasValue);
        Assert.All(plan.Rows, row => Assert.Equal(2, row.Cells.Count));
    }

    [Fact]
    public void NestedTableContributesToOuterRowHeight()
    {
        var plain = Table(1) with
        {
            Table = new DocumentTable
            {
                HeaderRow = false,
                Rows = [["Внешняя ячейка"]]
            }
        };
        var nested = plain with
        {
            Table = plain.Table! with
            {
                CellContents =
                [
                    [new DocumentTableCellContent
                    {
                        NestedTable = new DocumentTable
                        {
                            HeaderRow = false,
                            Rows = [["1", "2"], ["3", "4"]]
                        }
                    }]
                ]
            }
        };
        var style = Profile(160, 110);

        var plainHeight = paginator.Calculate(Content(plain), style).Blocks.Single().Rows.Single().HeightMm;
        var nestedHeight = paginator.Calculate(Content(nested), style).Blocks.Single().Rows.Single().HeightMm;

        Assert.True(nestedHeight > plainHeight);
    }

    [Fact]
    public void ExportedAutomaticPageBreaksDoNotTurnParagraphIntoPageBreakOrLoseText()
    {
        var text = string.Concat(Enumerable.Repeat("Текст для сохранения без потерь. ", 160));
        var content = Content(Text(text));
        var written = codec.Write(content, Profile(160, 110));

        Assert.False(written.IsError);
        using var stream = new MemoryStream(written.Value);
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read);
        using var entry = archive.GetEntry("word/document.xml")!.Open();
        var xml = XDocument.Load(entry);
        XNamespace w = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
        Assert.Contains(xml.Descendants(w + "br"), br => (string?)br.Attribute(w + "type") == "page");
        var read = codec.Read(written.Value);
        Assert.False(read.IsError);
        Assert.Equal(DocumentBlockType.Paragraph, read.Value.Blocks.Single().Type);
        Assert.Equal(text, read.Value.Blocks.Single().Text);

        var imported = codec.Import(written.Value);
        Assert.False(imported.IsError);
        Assert.True(imported.Value.IsNative);
        Assert.Equal(text, codec.Read(imported.Value.Content).Value.Blocks.Single().Text);
    }

    [Fact]
    public void ExportUsesBodyWidthAndPreventsSmallTableFromSplitting()
    {
        var written = codec.Write(Content(Table(3)), Profile(160, 110));
        Assert.False(written.IsError);
        using var stream = new MemoryStream(written.Value);
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read);
        using var entry = archive.GetEntry("word/document.xml")!.Open();
        var xml = XDocument.Load(entry);
        XNamespace w = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
        var rows = xml.Descendants(w + "tr").ToArray();
        Assert.All(rows, row => Assert.NotNull(row.Element(w + "trPr")?.Element(w + "cantSplit")));
        Assert.All(rows.Take(rows.Length - 1), row => Assert.All(row.Descendants(w + "p"),
            paragraph => Assert.NotNull(paragraph.Element(w + "pPr")?.Element(w + "keepNext"))));
        var gridWidth = xml.Descendants(w + "gridCol").Sum(column => (int)column.Attribute(w + "w")!);
        var expected = (160 - 30 - 10) * 1440 / 25.4;
        Assert.InRange(gridWidth, expected - 2, expected + 2);
    }

    [Fact]
    public void WiderPageNeedsFewerLinesAndManualLargeFontNeedsMoreSpace()
    {
        var text = string.Concat(Enumerable.Repeat("Одинаковый текст. ", 40));
        var content = Content(Text(text));
        var narrow = paginator.Calculate(content, Profile(120, 297));
        var wide = paginator.Calculate(content, Profile(210, 297));
        Assert.True(narrow.Blocks[0].Lines.Count > wide.Blocks[0].Lines.Count);

        var large = Text(text) with { Runs = [new DocumentTextRun
        {
            Text = text, Formatting = ParagraphStyleDefinition.Body() with { FontSizePt = 24 }
        }] };
        var changed = paginator.Calculate(Content(large), Profile(210, 297));
        Assert.True(changed.PageCount > wide.PageCount || changed.Blocks[0].HeightMm > wide.Blocks[0].HeightMm);
    }

    [Fact]
    public void OversizedTableRowIsMeasuredAcrossPagesWithoutLosingCellText()
    {
        var text = string.Concat(Enumerable.Repeat("Длинный текст ячейки. ", 160));
        var block = Table(1) with { Table = new DocumentTable
        {
            HeaderRow = false,
            Rows = [[text, "Короткая ячейка"]]
        } };

        var layout = paginator.Calculate(Content(block), Profile(160, 110));
        var row = layout.Blocks[0].Rows.Single();
        var lines = row.Cells[0].Lines;

        Assert.True(row.EndPageIndex > row.PageIndex);
        Assert.Equal(row.EndPageIndex + 1, layout.PageCount);
        Assert.Equal(text, string.Concat(lines.Select(line => text.Substring(line.Offset, line.Length))));
        Assert.All(lines, line => Assert.True(line.TopMm + line.HeightMm <= layout.PageHeightMm - layout.MarginBottomMm + 0.01));
    }

    [Fact]
    public void ExplicitPageBreakIsCountedOnce()
    {
        var layout = paginator.Calculate(Content(Text("До"), new DocumentBlock
        {
            Type = DocumentBlockType.PageBreak, Text = ""
        }, Text("После")), Profile(160, 110));

        Assert.Equal(2, layout.PageCount);
        Assert.Equal(1, layout.Blocks[2].PageIndex);
    }

    [Fact]
    public void GeneratedBreakOffsetsIncludeOriginalTabsAndNewlines()
    {
        var text = string.Concat(Enumerable.Repeat("Начало\tпроверяемой строки с переносом\n", 55));
        var content = Content(Text(text));
        var style = Profile(160, 110);
        var plan = paginator.Calculate(content, style).Blocks[0];
        var expected = plan.Lines.Where((line, index) => index > 0 && line.PageIndex > plan.Lines[index - 1].PageIndex)
            .Select(line => line.Offset).ToArray();
        var written = codec.Write(content, style);
        Assert.False(written.IsError);

        using var stream = new MemoryStream(written.Value);
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read);
        using var entry = archive.GetEntry("word/document.xml")!.Open();
        var xml = XDocument.Load(entry);
        XNamespace w = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
        XNamespace pagination = "urn:diplomagit:pagination:v1";
        var actual = new List<int>();
        var offset = 0;
        foreach (var node in xml.Descendants())
        {
            if (node.Parent?.Name != w + "r")
            {
                continue;
            }

            if (node.Name == w + "t") offset += node.Value.Length;
            else if (node.Name == w + "br" && node.Attribute(pagination + "generated") is not null) actual.Add(offset);
            else if (node.Name == w + "br" || node.Name == w + "tab") offset++;
        }

        Assert.Equal(expected, actual);
        Assert.Equal(text, codec.Read(written.Value).Value.Blocks.Single().Text);
    }

    [Fact]
    public void ContentsReservesSpaceForExistingHeadings()
    {
        var content = Content(
            new DocumentBlock { Type = DocumentBlockType.TableOfContents, Text = "" },
            Text("После оглавления"),
            new DocumentBlock { Type = DocumentBlockType.Heading1, Text = "Глава" },
            new DocumentBlock { Type = DocumentBlockType.Heading2, Text = "Раздел" });

        var layout = paginator.Calculate(content, Profile(210, 297));
        var contents = layout.Blocks[0];

        Assert.True(contents.ObjectHeightMm >= contents.LineHeightMm * 2);
        Assert.True(layout.Blocks[1].TopMm >= contents.TopMm + contents.ObjectHeightMm);
    }

    [Fact]
    public void ImageScalesToActualCustomPageAndGutter()
    {
        var style = Profile(160, 297);
        style = style with
        {
            Layout = style.Layout with
            {
                Page = style.Layout.Page with { GutterMm = 10 }
            }
        };
        var image = new DocumentBlock
        {
            Type = DocumentBlockType.Image,
            Text = "",
            Image = new DocumentImage
            {
                ContentType = "image/png",
                DataBase64 = "",
                WidthMm = 200,
                HeightMm = 100
            }
        };

        var layout = paginator.Calculate(Content(image), style);
        var actual = layout.Blocks[0];
        var available = layout.PageWidthMm - layout.MarginLeftMm - layout.MarginRightMm;

        Assert.True(actual.ObjectWidthMm <= available + 0.000001d);
        Assert.Equal(actual.ObjectWidthMm / 2, actual.ObjectHeightMm, 6);
    }

    [Fact]
    public void ChapterNumbersRestartAtFirstLevelAndEachChapterStartsANewPage()
    {
        var content = Content(
            Text("Вступительный текст"),
            new DocumentBlock { Type = DocumentBlockType.Heading1, Text = "Первая глава" },
            new DocumentBlock { Type = DocumentBlockType.Heading2, Text = "Подраздел" },
            new DocumentBlock { Type = DocumentBlockType.Heading1, Text = "Вторая глава" },
            new DocumentBlock { Type = DocumentBlockType.Heading1, Text = "Третья глава" });

        var layout = paginator.Calculate(content, Profile(210, 297));

        Assert.Equal("1.", layout.Blocks[1].Marker!.Trim());
        Assert.Equal("1.1.", layout.Blocks[2].Marker!.Trim());
        Assert.Equal("2.", layout.Blocks[3].Marker!.Trim());
        Assert.Equal("3.", layout.Blocks[4].Marker!.Trim());
        Assert.True(layout.Blocks[1].PageIndex > layout.Blocks[0].PageIndex);
        Assert.True(layout.Blocks[3].PageIndex > layout.Blocks[2].PageIndex);
        Assert.True(layout.Blocks[4].PageIndex > layout.Blocks[3].PageIndex);
    }

    [Fact]
    public void ImportedChapterStartsANewPageEvenWhenSourceUsedNaturalPagination()
    {
        var heading = new DocumentBlock
        {
            Type = DocumentBlockType.Heading1,
            Text = "Импортированная глава",
            SourceId = "body/p1",
            Formatting = ParagraphStyleDefinition.Body() with { PageBreakBefore = false }
        };

        var layout = paginator.Calculate(Content(Text("Предыдущий текст"), heading), Profile(210, 297));

        Assert.Equal(1, layout.Blocks[1].PageIndex);
    }

    [Fact]
    public void ChapterOverridesStartSeparatePagesAndKeepIndependentNumbers()
    {
        var style = Profile(210, 297);
        style = style with
        {
            BlockStyles = style.BlockStyles with
            {
                Styles = style.BlockStyles.Styles.Select(item => item.Kind == SemanticBlockKind.Heading1
                    ? item with { Paragraph = item.Paragraph with { PageBreakBefore = false } }
                    : item).ToArray()
            }
        };
        var content = Content(
            Text("Текст перед главами"),
            new DocumentBlock { Type = DocumentBlockType.Heading1, Text = "Первая глава" },
            Text("Основной текст"),
            new DocumentBlock { Type = DocumentBlockType.Heading1, Text = "Вторая глава" },
            new DocumentBlock { Type = DocumentBlockType.Heading1, Text = "Третья глава" });

        var layout = paginator.Calculate(content, style);
        var headings = layout.Blocks.Where(item => item.Marker is not null).ToArray();

        Assert.Equal(["1.", "2.", "3."], headings.Select(item => item.Marker!.Trim()).ToArray());
        Assert.Equal([1, 2, 3], headings.Select(item => item.PageIndex).ToArray());

        var written = codec.Write(content, style);
        Assert.False(written.IsError);
        using var stream = new MemoryStream(written.Value);
        using var archive = new ZipArchive(stream, ZipArchiveMode.Read);
        using var part = archive.GetEntry("word/document.xml")!.Open();
        var xml = XDocument.Load(part);
        XNamespace w = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
        var exportedHeadings = xml.Descendants(w + "p")
            .Where(paragraph => paragraph.Element(w + "pPr")?.Element(w + "pStyle")
                ?.Attribute(w + "val")?.Value == "Heading1");
        Assert.Equal(3, exportedHeadings.Count());
        Assert.All(exportedHeadings, paragraph =>
        {
            var pageBreak = paragraph.Element(w + "pPr")!.Element(w + "pageBreakBefore");
            Assert.NotNull(pageBreak);
            Assert.False((string?)pageBreak.Attribute(w + "val") is "0" or "false" or "off");
        });
    }

    [Fact]
    public void LongTableStartsWithCaptionAndContinuesOnFollowingPages()
    {
        var table = Table(40) with { Caption = "Длинная таблица" };
        var layout = paginator.Calculate(Content(Text("Текст перед таблицей"), table), Profile(160, 110));
        var plan = layout.Blocks[1];
        Assert.False(plan.KeepTableTogether);
        Assert.Equal(plan.PageIndex, plan.Rows[0].PageIndex);
        Assert.True(plan.Rows[^1].PageIndex > plan.PageIndex);
    }

    [Fact]
    public void OversizedFirstRowBeginsOnCaptionPageAndSplitsByLines()
    {
        var table = Table(1) with { Caption = "Высокая строка", Table = new DocumentTable
        {
            Rows = [new[] { string.Join('\n', Enumerable.Repeat("Строка ячейки", 50)), "Данные" }]
        } };
        var layout = paginator.Calculate(Content(table), Profile(160, 110));
        var plan = layout.Blocks[0];
        Assert.Equal(plan.PageIndex, plan.Rows[0].PageIndex);
        Assert.Equal(plan.PageIndex, plan.Rows[0].Cells[0].Lines[0].PageIndex);
        Assert.True(plan.Rows[0].EndPageIndex > plan.PageIndex);
    }

    private static DocumentStyleDefinition Profile(decimal width, decimal height)
    {
        var style = DocumentStyleDefinition.Gost7322017();
        return style with { Layout = style.Layout with { Page = style.Layout.Page with
        {
            WidthMm = width, HeightMm = height
        } } };
    }

    private static DocumentContent Content(params DocumentBlock[] blocks) => new() { Blocks = blocks };
    private static DocumentBlock Text(string value) => new() { Type = DocumentBlockType.Paragraph, Text = value };
    private static DocumentBlock Table(int rows) => new()
    {
        Type = DocumentBlockType.Table,
        Text = "",
        Table = new DocumentTable
        {
            Rows = Enumerable.Range(0, rows).Select(index => (IReadOnlyList<string>)["Ячейка " + index, "Данные"]).ToArray()
        }
    };
}
