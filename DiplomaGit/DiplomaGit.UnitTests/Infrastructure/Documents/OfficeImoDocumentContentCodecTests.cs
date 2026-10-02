using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Infrastructure.Documents;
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
}
