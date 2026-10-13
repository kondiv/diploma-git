using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Application.Contracts.Documents.Requests;
using DiplomaGit.Application.Documents.Validation;
using Xunit;

namespace DiplomaGit.UnitTests.Application.Documents;

public sealed class DocumentRequestValidatorTests
{
    [Fact]
    public async Task UpdateRejectsMissingContentWithoutThrowing()
    {
        var validator = new UpdateDocumentRequestValidator();
        var request = new UpdateDocumentRequest
        {
            Title = "Документ",
            Content = null!
        };

        var result = await validator.ValidateAsync(request);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, failure => failure.ErrorCode == "Documents.Content");
    }

    [Fact]
    public async Task UpdateRejectsMissingBlockCollectionWithoutThrowing()
    {
        var validator = new UpdateDocumentRequestValidator();
        var request = new UpdateDocumentRequest
        {
            Title = "Документ",
            Content = new DocumentContent { Blocks = null! }
        };

        var result = await validator.ValidateAsync(request);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, failure => failure.ErrorCode == "Documents.Content.Blocks");
    }

    [Fact]
    public async Task UpdateAllowsOmittedTitleAndStyle()
    {
        var validator = new UpdateDocumentRequestValidator();
        var request = new UpdateDocumentRequest
        {
            Content = new DocumentContent()
        };

        var result = await validator.ValidateAsync(request);

        Assert.True(result.IsValid);
    }
}
