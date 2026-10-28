// Проверяет безопасную передачу геометрии без загрузки бинарных данных изображения.
using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Application.Contracts.Documents.Requests;
using DiplomaGit.Application.Documents.Validation;
using DiplomaGit.Domain.Documents;
using Xunit;

namespace DiplomaGit.UnitTests.Application.Documents;

public sealed class DocumentLayoutValidationTests
{
    [Fact]
    public async Task LayoutAcceptsImageGeometryButSaveStillRequiresImageBytes()
    {
        var content = new DocumentContent
        {
            Blocks = [new DocumentBlock
            {
                Type = DocumentBlockType.Image,
                Text = string.Empty,
                Image = new DocumentImage
                {
                    DataBase64 = string.Empty,
                    ContentType = "image/png",
                    WidthMm = 100,
                    HeightMm = 80
                }
            }]
        };

        var layout = await new CalculateDocumentLayoutRequestValidator()
            .ValidateAsync(new CalculateDocumentLayoutRequest { Content = content });
        var save = await new UpdateDocumentRequestValidator()
            .ValidateAsync(new UpdateDocumentRequest { Content = content });

        Assert.True(layout.IsValid);
        Assert.False(save.IsValid);
    }

    [Fact]
    public async Task LayoutRejectsUnboundedImportedFormatting()
    {
        var paragraph = DocumentStyleDefinition.Gost7322017().BlockStyles
            .Get(SemanticBlockKind.Body).Paragraph;
        var request = new CalculateDocumentLayoutRequest
        {
            Content = new DocumentContent
            {
                Blocks = [new DocumentBlock
                {
                    Type = DocumentBlockType.Paragraph,
                    Text = "Проверка",
                    Formatting = paragraph with { FontSizePt = 100000 }
                }]
            }
        };

        var result = await new CalculateDocumentLayoutRequestValidator().ValidateAsync(request);

        Assert.False(result.IsValid);
    }
}
