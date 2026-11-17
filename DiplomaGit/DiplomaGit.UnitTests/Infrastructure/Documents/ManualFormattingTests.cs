using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Domain.Documents;
using DiplomaGit.Infrastructure.Documents;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Validation;
using Xunit;

namespace DiplomaGit.UnitTests.Infrastructure.Documents;

public sealed class ManualFormattingTests
{
    [Theory]
    [InlineData(TextAlignment.Left, false)]
    [InlineData(TextAlignment.Center, true)]
    [InlineData(TextAlignment.Right, false)]
    [InlineData(TextAlignment.Justify, true)]
    public void ChecklistAndAlignmentSurviveDocxRoundTrip(TextAlignment alignment, bool isChecked)
    {
        var codec = new OfficeImoDocumentContentCodec();
        var content = new DocumentContent
        {
            Blocks = [new DocumentBlock
            {
                Type = DocumentBlockType.Paragraph,
                BlockId = Guid.NewGuid(),
                Text = "Проверить сохранение текста",
                Alignment = alignment,
                Checked = isChecked
            }]
        };
        var written = codec.Write(content);
        Assert.False(written.IsError);
        using var stream = new MemoryStream(written.Value);
        using var package = WordprocessingDocument.Open(stream, false);
        Assert.Empty(new OpenXmlValidator(DocumentFormat.OpenXml.FileFormatVersions.Office2013).Validate(package));
        var justification = package.MainDocumentPart!.Document!.Descendants<DocumentFormat.OpenXml.Wordprocessing.Justification>().First();
        Assert.Equal(alignment == TextAlignment.Justify ? "both" : alignment.ToString().ToLowerInvariant(), justification.Val!.InnerText);
        var indentation = package.MainDocumentPart.Document.Descendants<DocumentFormat.OpenXml.Wordprocessing.Indentation>().First();
        Assert.Equal("0", indentation.FirstLine!.Value);
        Assert.Null(indentation.Hanging);
        Assert.Equal("0", (indentation.Start ?? indentation.Left)!.Value);
        Assert.Equal("0", (indentation.End ?? indentation.Right)!.Value);
        var restored = codec.Read(written.Value);
        Assert.False(restored.IsError);
        var block = Assert.Single(restored.Value.Blocks);
        Assert.Equal(content.Blocks.Single().Text, block.Text);
        Assert.Equal(alignment, block.Alignment);
        Assert.Equal(isChecked, block.Checked);
    }
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TableAlignmentSurvivesWithAndWithoutCaption(bool withCaption)
    {
        var codec = new OfficeImoDocumentContentCodec();
        var content = new DocumentContent
        {
            Blocks = [new DocumentBlock
            {
                Type = DocumentBlockType.Table,
                Text = "",
                Alignment = TextAlignment.Right,
                Caption = withCaption ? "Проверка" : null,
                Table = new DocumentTable { Rows = [["Первая ячейка", "Вторая ячейка"]] }
            }]
        };
        var written = codec.Write(content);
        Assert.False(written.IsError);
        var restored = codec.Read(written.Value);
        Assert.False(restored.IsError);
        var table = Assert.Single(restored.Value.Blocks);
        Assert.Equal(TextAlignment.Right, table.Alignment);
        Assert.Equal("Первая ячейка", table.Table!.Rows[0][0]);
    }

    [Theory]
    [InlineData(TextAlignment.Left)]
    [InlineData(TextAlignment.Center)]
    [InlineData(TextAlignment.Right)]
    [InlineData(TextAlignment.Justify)]
    public void ManualAlignmentOverridesNestedListIndentInDocx(TextAlignment alignment)
    {
        var codec = new OfficeImoDocumentContentCodec();
        var written = codec.Write(new DocumentContent
        {
            Blocks = [new DocumentBlock
            {
                Type = DocumentBlockType.NumberedList, Text = "Подпункт",
                ListLevel = 2, Alignment = alignment
            }]
        });
        Assert.False(written.IsError);
        using var stream = new MemoryStream(written.Value);
        using var package = WordprocessingDocument.Open(stream, false);
        var properties = package.MainDocumentPart!.Document!.Body!
            .Elements<DocumentFormat.OpenXml.Wordprocessing.Paragraph>().First().ParagraphProperties!;
        Assert.NotNull(properties.NumberingProperties);
        var indentation = properties.Indentation!;
        Assert.Equal("0", indentation.FirstLine!.Value);
        Assert.Null(indentation.Hanging);
        Assert.Equal("0", (indentation.Start ?? indentation.Left)!.Value);
        Assert.Equal("0", (indentation.End ?? indentation.Right)!.Value);
    }

    [Fact]
    public void ImageLargerThanFormerLimitPassesValidation()
    {
        var bytes = new byte[3 * 1024 * 1024];
        byte[] signature = [137, 80, 78, 71, 13, 10, 26, 10];
        signature.CopyTo(bytes, 0);
        var request = new DiplomaGit.Application.Contracts.Documents.Requests.UpdateDocumentRequest
        {
            Content = new DocumentContent
            {
                Blocks = [new DocumentBlock
                {
                    Type = DocumentBlockType.Image,
                    Text = "",
                    Image = new DocumentImage
                    {
                        DataBase64 = Convert.ToBase64String(bytes),
                        ContentType = "image/png"
                    }
                }]
            }
        };
        var validator = new DiplomaGit.Application.Documents.Validation.UpdateDocumentRequestValidator();
        Assert.True(validator.Validate(request).IsValid);
    }

    [Fact]
    public void HierarchicalListKeepsParentNumbersAfterSaving()
    {
        var codec = new OfficeImoDocumentContentCodec();
        int[] levels = [1, 2, 2, 1];
        var blocks = levels.Select((level, index) => new DocumentBlock
        {
            Type = DocumentBlockType.NumberedList,
            Text = "Пункт " + index,
            ListId = "hierarchy",
            ListLevel = level,
            ListIncludeParentNumbers = true
        }).ToArray();
        var written = codec.Write(new DocumentContent { Blocks = blocks });
        Assert.False(written.IsError);
        var read = codec.Read(written.Value);
        Assert.False(read.IsError);
        int?[] expectedLevels = [1, 2, 2, 1];
        Assert.Equal(expectedLevels, read.Value.Blocks.Select(block => block.ListLevel));
        Assert.All(read.Value.Blocks, block => Assert.True(block.ListIncludeParentNumbers));
        using var stream = new MemoryStream(written.Value);
        using var package = WordprocessingDocument.Open(stream, false);
        var markers = package.MainDocumentPart!.NumberingDefinitionsPart!.Numbering!
            .Descendants<DocumentFormat.OpenXml.Wordprocessing.LevelText>().Select(item => item.Val!.Value);
        Assert.Contains("%1.%2.", markers);
    }

}
