using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Domain.Documents;
using DiplomaGit.Infrastructure.Documents;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Validation;
using Xunit;

namespace DiplomaGit.UnitTests.Infrastructure.Documents;

public sealed class DocumentObjectsTests
{
    [Fact]
    public void RepeatedSourceLinksKeepOneBibliographyBookmarkAcrossSaves()
    {
        // Arrange
        var codec = new OfficeImoDocumentContentCodec();
        const string bookmark = "source_0123456789abcdef0123456789abcdef";
        var content = new DocumentContent { Blocks = [
            new() { Type = DocumentBlockType.Paragraph, Text = "См. [1] и [1]", Runs = [
                new() { Text = "См. " }, new() { Text = "[1]", Link = "#" + bookmark },
                new() { Text = " и " }, new() { Text = "[1]", Link = "#" + bookmark }
            ] },
            new() { Type = DocumentBlockType.StructuralHeading, Text = "СПИСОК ИСПОЛЬЗОВАННЫХ ИСТОЧНИКОВ" },
            new() { Type = DocumentBlockType.BibliographyItem, Text = "Автор. Книга. 2026.", Bookmark = bookmark,
                ListId = "bibliography", ListLevel = 1, ListStartAt = 1 }
        ] };

        // Act
        var first = codec.Write(content);
        var reopened = codec.Read(first.Value);
        var second = codec.Write(reopened.Value);
        var result = codec.Read(second.Value);

        // Assert
        Assert.False(result.IsError);
        Assert.Equal(bookmark, result.Value.Blocks.Single(block => block.Type == DocumentBlockType.BibliographyItem).Bookmark);
        Assert.Equal(2, result.Value.Blocks.First().Runs!.Count(run => run.Link == "#" + bookmark));
        using var stream = new MemoryStream(second.Value);
        using var word = WordprocessingDocument.Open(stream, false);
        Assert.Empty(new OpenXmlValidator(DocumentFormat.OpenXml.FileFormatVersions.Office2013).Validate(word));
    }

    [Fact]
    public void LegacyCaptionDashIsWrittenAsShortHyphen()
    {
        // Arrange
        var style = DocumentStyleDefinition.Gost7322017();
        style = style with { BlockStyles = style.BlockStyles with { Styles = style.BlockStyles.Styles.Select(block =>
            block.Kind == SemanticBlockKind.TableCaption ? block with { Caption = block.Caption! with { Separator = " — " } } : block).ToArray() } };
        var codec = new OfficeImoDocumentContentCodec();
        var content = new DocumentContent { Blocks = [new() {
            Type = DocumentBlockType.Table, Text = "", Caption = "Проверка", Table = new() { Rows = [new[] { "Текст в ячейке" }] }
        }] };

        // Act
        var result = codec.Write(content, style);
        var reopened = codec.Read(result.Value);

        // Assert
        using var stream = new MemoryStream(result.Value);
        using var word = WordprocessingDocument.Open(stream, false);
        Assert.Contains(" - Проверка", word.MainDocumentPart!.Document!.InnerText);
        Assert.Equal("Проверка", reopened.Value.Blocks.Single().Caption);
    }

    [Theory]
    [InlineData(LineSpacingMode.Exact, 18, "322")]
    [InlineData(LineSpacingMode.AtLeast, 8, "240")]
    [InlineData(LineSpacingMode.AtLeast, 18, "322")]
    public void PointSpacingIsMaterializedForGoogleDocsWithoutChangingProfile(LineSpacingMode mode, int points, string units)
    {
        // Arrange
        var style = DocumentStyleDefinition.Gost7322017();
        style = style with { BlockStyles = style.BlockStyles with { Styles = style.BlockStyles.Styles.Select(block =>
            block.Kind == SemanticBlockKind.Body ? block with { Paragraph = block.Paragraph with {
                FontFamily = "Calibri", FontSizePt = 11,
                LineSpacing = new() { Mode = mode, Value = points, Unit = MeasurementUnit.Point }
            } } : block).ToArray() } };
        var codec = new OfficeImoDocumentContentCodec();
        var content = new DocumentContent { Blocks = [new() { Type = DocumentBlockType.Paragraph, Text = "Текст" }] };

        // Act
        var result = codec.Write(content, style);

        // Assert
        Assert.False(result.IsError);
        using var stream = new MemoryStream(result.Value);
        using var word = WordprocessingDocument.Open(stream, false);
        Assert.Empty(new OpenXmlValidator(DocumentFormat.OpenXml.FileFormatVersions.Office2013).Validate(word));
        var spacing = word.MainDocumentPart!.Document!.Body!.Elements<DocumentFormat.OpenXml.Wordprocessing.Paragraph>()
            .Single().ParagraphProperties!.SpacingBetweenLines!;
        Assert.Equal(units, spacing.Line!.Value);
        Assert.Equal(DocumentFormat.OpenXml.Wordprocessing.LineSpacingRuleValues.Auto, spacing.LineRule!.Value);
        Assert.Equal(mode, style.BlockStyles.Get(SemanticBlockKind.Body).Paragraph.LineSpacing.Mode);
        Assert.Equal(points, style.BlockStyles.Get(SemanticBlockKind.Body).Paragraph.LineSpacing.Value);
    }

    [Fact]
    public void ContentsFieldDoesNotAddInvisibleParagraphsBeforeOrAfterEntries()
    {
        // Arrange
        var codec = new OfficeImoDocumentContentCodec();
        var content = new DocumentContent { Blocks = [
            new() { Type = DocumentBlockType.TableOfContents, Text = "" },
            new() { Type = DocumentBlockType.Heading1, Text = "Первая глава" },
            new() { Type = DocumentBlockType.Heading2, Text = "Подраздел" }
        ] };
        // Act
        var result = codec.Write(content);

        // Assert
        Assert.False(result.IsError);
        using var stream = new MemoryStream(result.Value);
        using var word = WordprocessingDocument.Open(stream, false);
        Assert.Empty(new OpenXmlValidator(DocumentFormat.OpenXml.FileFormatVersions.Office2013).Validate(word));
        var contents = word.MainDocumentPart!.Document!.Descendants<DocumentFormat.OpenXml.Wordprocessing.SdtContentBlock>().Single();
        var entries = contents.Elements<DocumentFormat.OpenXml.Wordprocessing.Paragraph>().ToArray();
        Assert.Equal(2, entries.Length);
        Assert.All(entries, entry => Assert.False(string.IsNullOrWhiteSpace(entry.InnerText)));
        Assert.Equal(3, contents.Descendants<DocumentFormat.OpenXml.Wordprocessing.FieldChar>().Count());
        Assert.Equal(content.Blocks.Select(block => block.Type), codec.Read(result.Value).Value.Blocks.Select(block => block.Type));
    }

    [Theory]
    [InlineData(DocumentBlockType.Table, "Таблица 17")]
    [InlineData(DocumentBlockType.Image, "Рисунок А.3")]
    public void ManualCaptionPrefixSurvivesSavesAndCanBeResetToAutomatic(DocumentBlockType type, string prefix)
    {
        var codec = new OfficeImoDocumentContentCodec();
        var block = new DocumentBlock
        {
            Type = type, Text = "", Caption = "Моё название", CaptionPrefix = prefix,
            Table = type == DocumentBlockType.Table ? new() { Rows = [new[] { "Ячейка" }] } : null,
            Image = type == DocumentBlockType.Image ? new()
            {
                DataBase64 = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+aXioAAAAASUVORK5CYII=",
                ContentType = "image/png", WidthMm = 25, HeightMm = 25, AltText = ""
            } : null
        };
        for (var attempt = 0; attempt < 3; attempt++)
        {
            var saved = codec.Write(new() { Blocks = [block] });
            Assert.False(saved.IsError);
            using var stream = new MemoryStream(saved.Value);
            using var word = WordprocessingDocument.Open(stream, false);
            Assert.Empty(new OpenXmlValidator(DocumentFormat.OpenXml.FileFormatVersions.Office2013).Validate(word));
            Assert.Contains(prefix, word.MainDocumentPart!.Document!.InnerText);
            block = Assert.Single(codec.Read(saved.Value).Value.Blocks);
            Assert.Equal(prefix, block.CaptionPrefix);
            Assert.Equal("Моё название", block.Caption);
        }
        var automatic = codec.Read(codec.Write(new() { Blocks = [block with { CaptionPrefix = null }] }).Value).Value;
        Assert.Null(Assert.Single(automatic.Blocks).CaptionPrefix);
        Assert.Equal("Моё название", automatic.Blocks.Single().Caption);
    }

    [Fact]
    public void ObjectsSurviveRepeatedSavesAndStyleChangesAsNativeWordElements()
    {
        var codec = new OfficeImoDocumentContentCodec();
        var content = new DocumentContent { Blocks = [
            new() { Type = DocumentBlockType.Heading1, Text = "Глава" },
            new() { Type = DocumentBlockType.TableOfContents, Text = "" },
            new() { Type = DocumentBlockType.Table, Text = "", Caption = "Название таблицы", Table = new() { Rows = [new[] { "Название", "Значение" }, new[] { "<текст>", "Первая\nВторая" }] } },
            new() { Type = DocumentBlockType.Image, Text = "", Caption = "Название рисунка", Image = new() { DataBase64 = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+aXioAAAAASUVORK5CYII=", ContentType = "image/png", WidthMm = 25, HeightMm = 25, AltText = "Проверка <&>" } },
            new() { Type = DocumentBlockType.Footnote, Text = "Источник & пояснение" },
            new() { Type = DocumentBlockType.PageBreak, Text = "" },
            new() { Type = DocumentBlockType.Heading9, Text = "Девятый уровень" },
            new() { Type = DocumentBlockType.Paragraph, Text = "Ручное выделение", Runs = [new() { Text = "Ручное выделение", Bold = true }] }
        ] };
        var style = DocumentStyleDefinition.Gost7322017();
        for (var iteration = 0; iteration < 3; iteration++)
        {
            var written = codec.Write(content, style);
            Assert.False(written.IsError);
            using var stream = new MemoryStream(written.Value);
            using var word = WordprocessingDocument.Open(stream, false);
            var errors = new OpenXmlValidator(DocumentFormat.OpenXml.FileFormatVersions.Office2013).Validate(word).ToArray();
            Assert.True(errors.Length == 0, string.Join("\n", errors.Select(error => error.Description + " " + error.Path?.XPath)));
            Assert.NotNull(word.MainDocumentPart!.FootnotesPart);
            Assert.Contains("Таблица 1 - Название таблицы", word.MainDocumentPart.Document!.InnerText);
            Assert.Contains("Рисунок 1 - Название рисунка", word.MainDocumentPart.Document.InnerText);
            Assert.Single(word.MainDocumentPart.ImageParts);
            var read = codec.Read(written.Value);
            Assert.False(read.IsError);
            Assert.Equal(content.Blocks.Select(b => b.Type), read.Value.Blocks.Select(b => b.Type));
            Assert.Equal(content.Blocks.Select(b => b.Text), read.Value.Blocks.Select(b => b.Text));
            Assert.Equal(content.Blocks.Select(b => b.Caption), read.Value.Blocks.Select(b => b.Caption));
            Assert.Null(read.Value.Blocks.First().Bookmark);
            Assert.Equal("<текст>", read.Value.Blocks.ElementAt(2).Table!.Rows[1][0]);
            Assert.Equal(content.Blocks.ElementAt(3).Image, read.Value.Blocks.ElementAt(3).Image);
            Assert.True(read.Value.Blocks.Last().Runs!.Single().Bold);
            content = read.Value;
            style = style with { BlockStyles = style.BlockStyles with { Styles = style.BlockStyles.Styles.Select(block => block with { Paragraph = block.Paragraph with { FontFamily = "Arial" } }).ToArray() } };
        }
    }

    [Fact]
    public void NumberingCanStartOnThirdPhysicalPageWithChosenFirstNumber()
    {
        var style = DocumentStyleDefinition.Gost7322017();
        style = style with { Layout = style.Layout with { PageNumbering = style.Layout.PageNumbering with { Enabled = true, FirstNumberedPage = 3, StartAt = 5 } } };
        var result = new OfficeImoDocumentContentCodec().Write(new DocumentContent { Blocks = [new() { Type = DocumentBlockType.Paragraph, Text = "Текст" }] }, style);
        Assert.False(result.IsError);
        using var stream = new MemoryStream(result.Value);
        using var word = WordprocessingDocument.Open(stream, false);
        Assert.Empty(new OpenXmlValidator(DocumentFormat.OpenXml.FileFormatVersions.Office2013).Validate(word));
        var footers = string.Join("\n", word.MainDocumentPart!.FooterParts.Select(part => part.Footer!.OuterXml));
        Assert.Contains("IF", footers);
        Assert.Contains("3 + 5", footers);
    }

    [Fact]
    public void DelayedNumberingUsesOnePageFieldAndPreservesSplitParagraph()
    {
        var style = DocumentStyleDefinition.Gost7322017();
        style = style with { Layout = style.Layout with { PageNumbering = style.Layout.PageNumbering with
        {
            Enabled = true, FirstNumberedPage = 3, StartAt = 1
        } } };
        var text = string.Concat(Enumerable.Repeat("Длинный текст для проверки номера страницы. ", 200));
        var codec = new OfficeImoDocumentContentCodec();
        var result = codec.Write(new DocumentContent { Blocks = [new() { Type = DocumentBlockType.Paragraph, Text = text }] }, style);
        Assert.False(result.IsError);
        using var stream = new MemoryStream(result.Value);
        using var word = WordprocessingDocument.Open(stream, false);
        Assert.Empty(new OpenXmlValidator(DocumentFormat.OpenXml.FileFormatVersions.Office2013).Validate(word));
        var footers = string.Join("\n", word.MainDocumentPart!.FooterParts.Select(part => part.Footer!.OuterXml));
        Assert.DoesNotContain(" IF ", footers);
        Assert.DoesNotContain("instrText", footers);
        var sections = word.MainDocumentPart.Document.Body!
            .Elements<DocumentFormat.OpenXml.Wordprocessing.SectionProperties>().Single();
        Assert.Equal("0", sections.GetFirstChild<DocumentFormat.OpenXml.Wordprocessing.TitlePage>()!
            .GetAttribute("val", "http://schemas.openxmlformats.org/wordprocessingml/2006/main").Value);
        Assert.Equal(text, Assert.Single(codec.Read(result.Value).Value.Blocks).Text);
    }

    [Fact]
    public void FinalTableDoesNotCreateAnExtraEditorBlock()
    {
        var codec = new OfficeImoDocumentContentCodec();
        var written = codec.Write(new DocumentContent { Blocks = [new() { Type = DocumentBlockType.Table, Text = "", Table = new() { Rows = [new List<string> { "Ячейка" }] } }] });
        Assert.False(written.IsError);
        Assert.Single(codec.Read(written.Value).Value.Blocks);
    }
}
