using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Infrastructure.Documents;
using DiplomaGit.Domain.Documents;
using OfficeIMO.Word;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Validation;
using System.IO.Compression;
using System.Xml.Linq;
using Xunit;

namespace DiplomaGit.UnitTests.Infrastructure.Documents;

public sealed class OfficeImoDocumentContentCodecTests
{
    [Fact]
    public void NestedListIndentStepComesFromProfile()
    {
        var style = DocumentStyleDefinition.Gost7322017();
        var definition = style.BlockStyles.Get(SemanticBlockKind.NumberedList);
        style = style with { BlockStyles = style.BlockStyles with { Styles = style.BlockStyles.Styles
            .Select(block => block.Kind == SemanticBlockKind.NumberedList ? block with
            { List = definition.List! with { LevelIndentStepMm = 7 } } : block).ToArray() } };
        var encoded = new OfficeImoDocumentContentCodec().Write(new DocumentContent { Blocks = [
            new DocumentBlock { Type = DocumentBlockType.NumberedList, Text = "Подпункт", ListLevel = 2 }
        ] }, style);
        Assert.False(encoded.IsError);
        using var stream = new MemoryStream(encoded.Value);
        using var zip = new ZipArchive(stream, ZipArchiveMode.Read);
        using var part = zip.GetEntry("word/document.xml")!.Open();
        var document = XDocument.Load(part);
        XNamespace w = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
        var indent = document.Descendants(w + "p").First().Element(w + "pPr")!.Element(w + "ind")!;
        var left = (string?)(indent.Attribute(w + "start") ?? indent.Attribute(w + "left"));
        Assert.Equal(Math.Round(19.5m * 1440 / 25.4m).ToString(System.Globalization.CultureInfo.InvariantCulture), left);
    }

    [Fact]
    public void DefaultHeadingAndListNumberingUsePeriodsAndSeparateDecimalFromBulletLists()
    {
        // Arrange
        var codec = new OfficeImoDocumentContentCodec();
        var content = new DocumentContent { Blocks = [
            new DocumentBlock { Type = DocumentBlockType.StructuralHeading, Text = "ВВЕДЕНИЕ" },
            new DocumentBlock { Type = DocumentBlockType.Heading1, Text = "ТЕОРЕТИЧЕСКАЯ ЧАСТЬ" },
            new DocumentBlock { Type = DocumentBlockType.Heading2, Text = "Подраздел" },
            new DocumentBlock { Type = DocumentBlockType.NumberedList, Text = "Первый" },
            new DocumentBlock { Type = DocumentBlockType.NumberedList, Text = "Второй" },
            new DocumentBlock { Type = DocumentBlockType.UnorderedList, Text = "Маркер" }
        ] };

        // Act
        var written = codec.Write(content);

        // Assert
        Assert.False(written.IsError);
        using var stream = new MemoryStream(written.Value);
        using var word = WordprocessingDocument.Open(stream, false);
        Assert.Empty(new OpenXmlValidator(DocumentFormat.OpenXml.FileFormatVersions.Office2013).Validate(word));
        XNamespace w = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
        var xml = XDocument.Parse(word.MainDocumentPart!.Document!.OuterXml);
        var numbering = XDocument.Parse(word.MainDocumentPart.NumberingDefinitionsPart!.Numbering!.OuterXml);
        var paragraphs = xml.Descendants(w + "body").Single().Elements(w + "p").ToArray();
        XElement LevelFor(int paragraph, int level = 0)
        {
            var id = (string?)paragraphs[paragraph].Element(w + "pPr")!.Element(w + "numPr")!.Element(w + "numId")!.Attribute(w + "val");
            var abstractId = (string?)numbering.Root!.Elements(w + "num").Single(item => (string?)item.Attribute(w + "numId") == id)
                .Element(w + "abstractNumId")!.Attribute(w + "val");
            return numbering.Root.Elements(w + "abstractNum").Single(item => (string?)item.Attribute(w + "abstractNumId") == abstractId)
                .Elements(w + "lvl").Single(item => (int?)item.Attribute(w + "ilvl") == level);
        }
        Assert.Null(paragraphs[0].Element(w + "pPr")!.Element(w + "numPr"));
        for (var index = 1; index <= 2; index++)
        {
            Assert.Null(paragraphs[index].Element(w + "pPr")!.Element(w + "numPr"));
            Assert.Equal("Heading" + index, (string?)paragraphs[index].Element(w + "pPr")!.Element(w + "pStyle")!.Attribute(w + "val"));
            Assert.Equal((index - 1).ToString(System.Globalization.CultureInfo.InvariantCulture),
                (string?)paragraphs[index].Element(w + "pPr")!.Element(w + "outlineLvl")!.Attribute(w + "val"));
        }
        Assert.Equal("1. ТЕОРЕТИЧЕСКАЯ ЧАСТЬ", string.Concat(paragraphs[1].Descendants(w + "t").Select(text => text.Value)));
        Assert.Equal("1.1. Подраздел", string.Concat(paragraphs[2].Descendants(w + "t").Select(text => text.Value)));
        Assert.Equal("decimal", (string?)LevelFor(3).Element(w + "numFmt")!.Attribute(w + "val"));
        Assert.Equal("%1.", (string?)LevelFor(3).Element(w + "lvlText")!.Attribute(w + "val"));
        Assert.Equal("space", (string?)LevelFor(3).Element(w + "suff")!.Attribute(w + "val"));
        Assert.Equal("bullet", (string?)LevelFor(5).Element(w + "numFmt")!.Attribute(w + "val"));
        Assert.Equal("•", (string?)LevelFor(5).Element(w + "lvlText")!.Attribute(w + "val"));
        var headingFont = paragraphs[1].Elements(w + "r").First().Element(w + "rPr")!;
        Assert.Equal("Times New Roman", (string?)headingFont.Element(w + "rFonts")!.Attribute(w + "ascii"));
        Assert.Equal("36", (string?)headingFont.Element(w + "sz")!.Attribute(w + "val"));
        Assert.Equal("1", (string?)headingFont.Element(w + "b")!.Attribute(w + "val"));
        var listFont = LevelFor(3).Element(w + "rPr")!;
        Assert.Equal("Times New Roman", (string?)listFont.Element(w + "rFonts")!.Attribute(w + "ascii"));
        Assert.Equal("28", (string?)listFont.Element(w + "sz")!.Attribute(w + "val"));
        Assert.Equal("0", (string?)listFont.Element(w + "b")!.Attribute(w + "val"));
        Assert.Equal(content.Blocks.Select(block => block.Text), codec.Read(written.Value).Value.Blocks.Select(block => block.Text));
    }

    [Fact]
    public void StandardHeadingLevelsAndGeneratedNumbersSurviveRepeatedSavesWithoutBecomingLists()
    {
        // Arrange
        var codec = new OfficeImoDocumentContentCodec();
        var types = Enumerable.Range(1, 9).Select(level => Enum.Parse<DocumentBlockType>("Heading" + level)).ToArray();
        var profile = DocumentStyleDefinition.Gost7322017();
        profile = profile with { Rules = profile.Rules with { HeadingNumbering = profile.Rules.HeadingNumbering with { MaximumDepth = 9 } } };
        var content = new DocumentContent { Blocks = types.Select(type => new DocumentBlock
            { Type = type, Text = "Заголовок", Runs = [new DocumentTextRun { Text = "Заголовок", Bold = true }] }).ToArray() };
        XNamespace w = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";

        for (var iteration = 0; iteration < 3; iteration++)
        {
            // Act
            var written = codec.Write(content, profile);
            Assert.False(written.IsError);
            var read = codec.Read(written.Value);

            // Assert
            Assert.False(read.IsError);
            Assert.Equal(types, read.Value.Blocks.Select(block => block.Type));
            Assert.All(read.Value.Blocks, block =>
            {
                Assert.Equal("Заголовок", block.Text);
                Assert.True(Assert.Single(block.Runs!).Bold);
            });
            using var stream = new MemoryStream(written.Value);
            using var word = WordprocessingDocument.Open(stream, false);
            Assert.Empty(new OpenXmlValidator(DocumentFormat.OpenXml.FileFormatVersions.Office2013).Validate(word));
            var xml = XDocument.Parse(word.MainDocumentPart!.Document!.OuterXml);
            var paragraphs = xml.Descendants(w + "body").Single().Elements(w + "p").ToArray();
            Assert.Equal(9, paragraphs.Length);
            for (var index = 0; index < 9; index++)
            {
                Assert.Equal("Heading" + (index + 1), (string?)paragraphs[index].Element(w + "pPr")!.Element(w + "pStyle")!.Attribute(w + "val"));
                Assert.Null(paragraphs[index].Element(w + "pPr")!.Element(w + "numPr"));
                Assert.Equal(2, paragraphs[index].Elements(w + "r").Count());
            }
            content = read.Value;
        }
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(false, false)]
    [InlineData(false, null)]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(true, null)]
    public void ManualBoldSurvivesReopeningAndChangingTheProfile(bool profileBold, bool? manualBold)
    {
        // Arrange
        var codec = new OfficeImoDocumentContentCodec();
        var content = new DocumentContent { Blocks = [new DocumentBlock
        {
            Type = DocumentBlockType.Paragraph, Text = "До выделение после",
            Runs = [new DocumentTextRun { Text = "До " },
                new DocumentTextRun { Text = "выделение", Bold = manualBold, Link = "https://example.org" },
                new DocumentTextRun { Text = " после" }]
        }] };
        var style = DocumentStyleDefinition.Gost7322017();
        var body = style.BlockStyles.Get(SemanticBlockKind.Body);

        for (var iteration = 0; iteration < 3; iteration++)
        {
            var bold = iteration % 2 == 0 ? profileBold : !profileBold;
            style = style with { BlockStyles = style.BlockStyles with { Styles =
                [.. style.BlockStyles.Styles.Where(item => item.Kind != SemanticBlockKind.Body),
                    body with { Paragraph = body.Paragraph with { Bold = bold, FontSizePt = 14 + iteration } }] } };

            // Act
            var written = codec.Write(content, style);
            var read = written.IsError ? default : codec.Read(written.Value);

            // Assert
            Assert.False(written.IsError);
            Assert.False(read.IsError);
            var block = Assert.Single(read.Value.Blocks);
            Assert.Equal("До выделение после", block.Text);
            Assert.NotNull(block.Runs);
            Assert.Equal(manualBold, block.Runs.Single(run => run.Link is not null).Bold);
            Assert.All(block.Runs.Where(run => run.Link is null), run => Assert.Null(run.Bold));
            using var stream = new MemoryStream(written.Value);
            using var word = WordprocessingDocument.Open(stream, false);
            var errors = new OpenXmlValidator(DocumentFormat.OpenXml.FileFormatVersions.Office2013).Validate(word).ToArray();
            Assert.Empty(errors);
            Assert.NotNull(word.MainDocumentPart);
            Assert.NotNull(word.MainDocumentPart.Document);
            var xml = XDocument.Parse(word.MainDocumentPart.Document.OuterXml);
            XNamespace w = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
            var linkedRun = xml.Descendants(w + "hyperlink").Single().Element(w + "r")!;
            Assert.Equal(manualBold ?? bold ? "1" : "0", (string?)linkedRun.Element(w + "rPr")!.Element(w + "b")!.Attribute(w + "val"));
            Assert.Equal(((14 + iteration) * 2).ToString(System.Globalization.CultureInfo.InvariantCulture),
                (string?)linkedRun.Element(w + "rPr")!.Element(w + "sz")!.Attribute(w + "val"));
            content = read.Value;
        }
    }

    [Fact]
    public void EveryListNumberFormatProducesValidWordNumbering()
    {
        foreach (var format in Enum.GetValues<ListNumberFormat>())
        {
            var style = DocumentStyleDefinition.Gost7322017();
            var list = style.BlockStyles.Get(SemanticBlockKind.NumberedList);
            style = style with { BlockStyles = style.BlockStyles with { Styles =
                [.. style.BlockStyles.Styles.Where(item => item.Kind != SemanticBlockKind.NumberedList),
                    list with { List = list.List! with { NumberFormat = format, Marker = format == ListNumberFormat.Bullet ? "✓" : "%1)", IncludeParentNumbers = true } }] } };
            var content = new DocumentContent { Blocks = [new DocumentBlock
                { Type = DocumentBlockType.NumberedList, Text = "Пункт", ListLevel = 3 }] };
            var written = new OfficeImoDocumentContentCodec().Write(content, style);
            Assert.False(written.IsError);
            using var stream = new MemoryStream(written.Value);
            using var word = WordprocessingDocument.Open(stream, false);
            var errors = new OpenXmlValidator(DocumentFormat.OpenXml.FileFormatVersions.Office2013).Validate(word).ToArray();
            Assert.True(errors.Length == 0, format + ": " + string.Join("\n", errors.Select(error => error.Description)));
        }
    }

    [Fact]
    public void FirstAndEvenPageHeadersAndPageNumberFieldsUseTheirOwnFormatting()
    {
        var style = DocumentStyleDefinition.Gost7322017();
        style = style with { Layout = style.Layout with
        {
            HeaderFooter = style.Layout.HeaderFooter with
            {
                DifferentFirstPage = true, DifferentOddAndEvenPages = true,
                FirstPageHeader = HeaderFooterContentDefinition.Empty with
                {
                    Enabled = true, Text = "Первая страница",
                    Paragraph = ParagraphStyleDefinition.Body() with { FontFamily = "Arial", FontSizePt = 11 }
                },
                EvenPageHeader = HeaderFooterContentDefinition.Empty with { Enabled = true, Text = "Чётная страница" }
            },
            PageNumbering = style.Layout.PageNumbering with { ShowOnFirstPage = true, Prefix = "стр. ", Suffix = " /", StartAt = 4 }
        } };
        var written = new OfficeImoDocumentContentCodec().Write(DiplomaGit.Application.Documents.DocumentContentFactory.AcademicDraft(), style);
        Assert.False(written.IsError);
        using var stream = new MemoryStream(written.Value);
        using var word = WordprocessingDocument.Open(stream, false);
        var errors = new OpenXmlValidator(DocumentFormat.OpenXml.FileFormatVersions.Office2013).Validate(word).ToArray();
        Assert.True(errors.Length == 0, string.Join("\n", errors.Select(error => error.Description)));
        Assert.Contains(word.MainDocumentPart!.HeaderParts, part => part.Header is not null && part.Header.InnerText.Contains("Первая страница", StringComparison.Ordinal)
            && part.Header.OuterXml.Contains("Arial", StringComparison.Ordinal));
        Assert.Contains(word.MainDocumentPart.HeaderParts, part => part.Header?.InnerText.Contains("Чётная страница", StringComparison.Ordinal) == true);
        Assert.Equal(3, word.MainDocumentPart.FooterParts.Count(part => part.Footer?.InnerText.Contains("стр. ", StringComparison.Ordinal) == true));
    }

    [Fact]
    public void ListsLinksBookmarksAndAdvancedFormattingSurviveRepeatedEditsAsValidWordXml()
    {
        var codec = new OfficeImoDocumentContentCodec();
        var definition = DocumentStyleDefinition.Gost7322017();
        var body = definition.BlockStyles.Get(SemanticBlockKind.Body);
        definition = definition with
        {
            BlockStyles = definition.BlockStyles with
            {
                Styles = [.. definition.BlockStyles.Styles.Where(item => item.Kind != SemanticBlockKind.Body), body with
                {
                    Paragraph = body.Paragraph with
                    {
                        CharacterScalePercent = 120,
                        Underline = true,
                        Advanced = new AdvancedParagraphDefinition
                        {
                            UnderlinePattern = UnderlinePattern.Wave, PositionPt = 2, KerningPt = 12,
                            HighlightColor = "#FFFF00", ShadingColor = "#EEEEEE", ScriptPosition = ScriptPosition.Superscript,
                            Tabs = [new TabStopDefinition { PositionMm = 30, Alignment = TabAlignment.Decimal, Leader = TabLeader.Dots }],
                            Borders = new ParagraphBordersDefinition { Bottom = true, Pattern = BorderPattern.Double }
                        }
                    }
                }]
            }
        };
        var content = new DocumentContent
        {
            Blocks =
            [
                new DocumentBlock { Type = DocumentBlockType.Heading1, Text = "UPPERCASE CHAPTER", Bookmark = "chapter" },
                new DocumentBlock { Type = DocumentBlockType.StructuralHeading, Text = "Введение" },
                new DocumentBlock { Type = DocumentBlockType.Paragraph, Text = "Источник\tи раздел\nтекст", Runs =
                [
                    new DocumentTextRun { Text = "Источник", Link = "https://example.org/?x=1&y=2" },
                    new DocumentTextRun { Text = "\tи " }, new DocumentTextRun { Text = "раздел", Link = "#chapter" },
                    new DocumentTextRun { Text = "\nтекст" }
                ] },
                new DocumentBlock { Type = DocumentBlockType.NumberedList, Text = "Пять", ListId = "numbers", ListStartAt = 5 },
                new DocumentBlock { Type = DocumentBlockType.NumberedList, Text = "Шесть", ListId = "numbers" },
                new DocumentBlock { Type = DocumentBlockType.UnorderedList, Text = "Вложенный пункт", ListLevel = 2 },
                new DocumentBlock { Type = DocumentBlockType.LetteredList, Text = "Буква" }
            ]
        };

        for (var iteration = 0; iteration < 3; iteration++)
        {
            var written = codec.Write(content, definition);
            Assert.False(written.IsError);
            using var stream = new MemoryStream(written.Value);
            using (var word = WordprocessingDocument.Open(stream, false))
            {
                var errors = new OpenXmlValidator(DocumentFormat.OpenXml.FileFormatVersions.Office2013).Validate(word).ToArray();
                Assert.True(errors.Length == 0, string.Join("\n", errors.Select(error => error.Description + " " + error.Path?.XPath)));
            }
            stream.Position = 0;
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true))
            {
                using var entry = zip.GetEntry("word/document.xml")!.Open();
                var xml = XDocument.Load(entry);
                XNamespace w = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
                Assert.Contains(xml.Descendants(w + "w"), element => (string?)element.Attribute(w + "val") == "120");
                Assert.Contains(xml.Descendants(w + "bottom"), element => (string?)element.Attribute(w + "val") == "double");
                var nestedListIndent = xml.Root!.Element(w + "body")!.Elements(w + "p").ElementAt(5).Element(w + "pPr")!.Element(w + "ind")!;
                Assert.Equal("1417", (string?)(nestedListIndent.Attribute(w + "start") ?? nestedListIndent.Attribute(w + "left")));
                Assert.Equal("354", (string?)nestedListIndent.Attribute(w + "hanging"));
            }
            var read = codec.Read(written.Value);
            Assert.False(read.IsError);
            var blocks = read.Value.Blocks.ToArray();
            Assert.Equal(DocumentBlockType.Heading1, blocks[0].Type);
            Assert.Equal("chapter", blocks[0].Bookmark);
            Assert.Equal(DocumentBlockType.StructuralHeading, blocks[1].Type);
            Assert.Equal(content.Blocks.ElementAt(2).Runs, blocks[2].Runs);
            Assert.Equal(5, blocks[3].ListStartAt);
            Assert.Equal(blocks[3].ListId, blocks[4].ListId);
            Assert.Equal(2, blocks[5].ListLevel);
            content = read.Value;
        }
    }

    [Fact]
    public void ContentRoundTripPreservesSupportedBlocks()
    {
        var codec = new OfficeImoDocumentContentCodec();
        var content = new DocumentContent
        {
            Blocks =
            [
                new DocumentBlock { Type = DocumentBlockType.StructuralHeading, Text = "ВВЕДЕНИЕ" },
                new DocumentBlock { Type = DocumentBlockType.Heading1, Text = "Раздел" },
                new DocumentBlock { Type = DocumentBlockType.Heading2, Text = "Подраздел" },
                new DocumentBlock { Type = DocumentBlockType.Heading3, Text = "Пункт" },
                new DocumentBlock { Type = DocumentBlockType.Heading4, Text = "Подпункт" },
                new DocumentBlock { Type = DocumentBlockType.Paragraph, Text = "Основной текст" }
            ]
        };

        var written = codec.Write(content);
        Assert.False(written.IsError);
        Assert.NotEmpty(written.Value);

        var read = codec.Read(written.Value);

        Assert.False(read.IsError);
        Assert.Equal(content.Blocks, read.Value.Blocks);
    }

    [Fact]
    public void NewDraftContainsOnlyAnEmptyParagraph()
    {
        var codec = new OfficeImoDocumentContentCodec();

        var written = codec.Write(
            DiplomaGit.Application.Documents.DocumentContentFactory.AcademicDraft(),
            DocumentStyleDefinition.Gost7322017());

        Assert.False(written.IsError);
        using var stream = new MemoryStream(written.Value, writable: false);
        using var document = WordDocument.Load(stream);
        var introduction = Assert.Single(document.Paragraphs);
        Assert.True(string.IsNullOrEmpty(introduction.Text));
        Assert.Equal(DocumentBlockType.Paragraph, codec.Read(written.Value).Value.Blocks.Single().Type);
        using var xmlStream = new MemoryStream(written.Value);
        using var archive = new ZipArchive(xmlStream);
        using var documentXml = archive.GetEntry("word/document.xml")!.Open();
        XNamespace w = "http://schemas.openxmlformats.org/wordprocessingml/2006/main";
        Assert.All(XDocument.Load(documentXml).Descendants(w + "pageBreakBefore"),
            element => Assert.Equal("0", (string?)element.Attribute(w + "val")));
    }

    [Fact]
    public void InvalidDocxReturnsApplicationError()
    {
        var codec = new OfficeImoDocumentContentCodec();

        var result = codec.Read([1, 2, 3]);

        Assert.True(result.IsError);
        Assert.Equal("Documents.InvalidStoredContent", result.FirstError.Code);
    }

    [Fact]
    public void RepeatedEditPreservesConfiguredFormatting()
    {
        var codec = new OfficeImoDocumentContentCodec();
        var style = DocumentStyleDefinition.Gost7322017();
        var initial = new DocumentContent
        {
            Blocks =
            [
                new DocumentBlock { Type = DocumentBlockType.Paragraph, Text = "Первый абзац" }
            ]
        };

        var firstWrite = codec.Write(initial, style);
        Assert.False(firstWrite.IsError);
        var read = codec.Read(firstWrite.Value);
        Assert.False(read.IsError);

        var edited = new DocumentContent
        {
            Blocks =
            [
                .. read.Value.Blocks,
                new DocumentBlock { Type = DocumentBlockType.Paragraph, Text = "Второй абзац" }
            ]
        };
        var secondWrite = codec.Write(edited, style);
        Assert.False(secondWrite.IsError);

        using var stream = new MemoryStream(secondWrite.Value, writable: false);
        using var document = WordDocument.Load(stream);
        var paragraphs = document.Paragraphs.ToArray();

        Assert.Equal(2, paragraphs.Length);
        Assert.All(paragraphs, paragraph =>
        {
            Assert.Equal("Times New Roman", paragraph.FontFamily);
            Assert.Equal(14d, paragraph.FontSizePoints);
            Assert.Equal(360, paragraph.LineSpacing);
            Assert.Equal(WordParagraphAlignment.Both, paragraph.ParagraphAlignment);
        });
        Assert.Equal(3d, document.Sections[0].Margins.LeftCentimeters!.Value, precision: 3);
        Assert.Equal(1d, document.Sections[0].Margins.RightCentimeters!.Value, precision: 3);
        Assert.False(document.Sections[0].DifferentFirstPage);
        Assert.Equal(3, document.Sections[0].PageNumberSettings.StartNumber);
    }
}
