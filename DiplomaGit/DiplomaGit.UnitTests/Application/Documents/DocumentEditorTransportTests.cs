using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Application.Contracts.Documents.Responses;
using DiplomaGit.Application.Documents;
using Xunit;

namespace DiplomaGit.UnitTests.Application.Documents;

public sealed class DocumentEditorTransportTests
{
    [Fact]
    public void ImagesAreDeduplicatedAndOmittedFromRepeatedResponsesWithoutChangingSource()
    {
        var image = new DocumentImage { ContentType = "image/png", DataBase64 = "aW1hZ2U=", AltText = "Фото" };
        var response = new DocumentEditorResponse
        {
            Html = "<div><img src='data:image/png;base64,aW1hZ2U='><img src='data:image/png;base64,aW1hZ2U='></div>",
            Document = new DocumentDetailsResponse
            {
                Id = Guid.CreateVersion7(), Title = "Тест", CommitSha = "sha",
                Content = new DocumentContent { Blocks = [
                    new DocumentBlock { Type = DocumentBlockType.Image, Text = "", Image = image },
                    new DocumentBlock { Type = DocumentBlockType.Table, Text = "", Table = new DocumentTable
                    {
                        Rows = [new[] { "" }], CellContents = [new[] { new DocumentTableCellContent { Images = [image] } }]
                    } }
                ] }
            }
        };
        var initial = DocumentEditorTransport.Optimize(response);
        var asset = Assert.Single(initial.Assets);
        Assert.Equal(image.DataBase64, asset.Value.DataBase64);
        Assert.DoesNotContain("base64", initial.Html);
        Assert.Equal("", initial.Document.Content.Blocks.First().Image!.DataBase64);
        Assert.Equal("", initial.Document.Content.Blocks.Last().Table!.CellContents![0][0].Images[0].DataBase64);
        Assert.Equal("aW1hZ2U=", response.Document.Content.Blocks.First().Image!.DataBase64);
        var repeated = DocumentEditorTransport.Optimize(response, [asset.Key]);
        Assert.Empty(repeated.Assets);
        Assert.Equal(initial.Html, repeated.Html);
    }
}
