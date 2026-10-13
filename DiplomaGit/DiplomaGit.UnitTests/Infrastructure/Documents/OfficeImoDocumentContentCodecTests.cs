using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Infrastructure.Documents;
using DiplomaGit.Domain.Documents;
using OfficeIMO.Word;
using Xunit;

namespace DiplomaGit.UnitTests.Infrastructure.Documents;

public sealed class OfficeImoDocumentContentCodecTests
{
    [Fact]
    public void ContentRoundTripPreservesSupportedBlocks()
    {
        var codec = new OfficeImoDocumentContentCodec();
        var content = new DocumentContent
        {
            Blocks =
            [
                new DocumentBlock { Type = DocumentBlockType.Heading1, Text = "Раздел" },
                new DocumentBlock { Type = DocumentBlockType.Heading2, Text = "Подраздел" },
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
        Assert.Equal(1.5d, document.Sections[0].Margins.RightCentimeters!.Value, precision: 3);
    }
}
