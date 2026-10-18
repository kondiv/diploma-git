using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Application.Contracts.Documents.Requests;
using DiplomaGit.Application.Documents.Validation;
using Xunit;

namespace DiplomaGit.UnitTests.Application.Documents;

public sealed class DocumentRequestValidatorTests
{
    [Theory]
    [InlineData("https://example.org/path?x=1&y=2", true)]
    [InlineData("mailto:student@example.org", true)]
    [InlineData("javascript:alert(1)", false)]
    [InlineData("data:text/html,abc", false)]
    [InlineData("file:///C:/Windows", false)]
    [InlineData("/relative/path", false)]
    public async Task LinksAcceptOnlyDocumentSafeSchemes(string link, bool expected)
    {
        var request = new UpdateDocumentRequest { Content = new DocumentContent
        {
            Blocks = [new DocumentBlock { Type = DocumentBlockType.Paragraph, Text = "Ссылка",
                Runs = [new DocumentTextRun { Text = "Ссылка", Link = link }] }]
        } };

        Assert.Equal(expected, (await new UpdateDocumentRequestValidator().ValidateAsync(request)).IsValid);
    }

    [Fact]
    public async Task LinksCannotReplaceTextOrReferenceAMissingBookmark()
    {
        var request = new UpdateDocumentRequest { Content = new DocumentContent
        {
            Blocks = [new DocumentBlock { Type = DocumentBlockType.Paragraph, Text = "Текст",
                Runs = [new DocumentTextRun { Text = "Другой текст", Link = "#missing" }] }]
        } };
        var result = await new UpdateDocumentRequestValidator().ValidateAsync(request);
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.ErrorMessage.Contains("runs", StringComparison.Ordinal));
        Assert.Contains(result.Errors, error => error.ErrorMessage.Contains("закладку", StringComparison.Ordinal));
    }

    [Fact]
    public async Task NullBlockReturnsValidationErrorsWithoutThrowing()
    {
        var request = new UpdateDocumentRequest { Content = new DocumentContent { Blocks = [null!] } };
        Assert.False((await new UpdateDocumentRequestValidator().ValidateAsync(request)).IsValid);
    }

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
