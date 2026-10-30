using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Domain.Documents;
using DiplomaGit.Infrastructure.Documents;
using Xunit;

namespace DiplomaGit.UnitTests.Infrastructure.Documents;

public sealed class DocumentBlockIdentityTests
{
    [Fact]
    public void NativeDocxKeepsBlockIdWhenTextChanges()
    {
        var codec = new OfficeImoDocumentContentCodec();
        var id = Guid.CreateVersion7();
        
        var original = new DocumentContent
        {
            Blocks = [new DocumentBlock { BlockId = id, Type = DocumentBlockType.Paragraph, Text = "Первый текст" }]
        };

        var bytes = codec.Write(original).Value;
        var read = codec.Read(bytes).Value;
        var changed = read with { Blocks = [read.Blocks.Single() with { Text = "Изменённый текст" }] };
        var saved = codec.Write(changed).Value;
        var reopened = codec.Read(saved).Value;

        Assert.Equal(id, read.Blocks.Single().BlockId);
        Assert.Equal(id, reopened.Blocks.Single().BlockId);
    }
}
