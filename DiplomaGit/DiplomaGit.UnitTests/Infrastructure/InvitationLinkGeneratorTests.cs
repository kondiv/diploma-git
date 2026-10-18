using DiplomaGit.Infrastructure.Invitations;
using Microsoft.Extensions.Options;
using Xunit;

namespace DiplomaGit.UnitTests.Infrastructure;

public sealed class InvitationLinkGeneratorTests
{
    [Fact]
    public void MissingApplicationUrlReturnsAnExpectedError()
    {
        // Arrange
        var generator = new InvitationLinkGenerator(Options.Create(new InvitationLinkOptions()));
        var invitationId = Guid.CreateVersion7();

        // Act
        var result = generator.Create(invitationId);

        // Assert
        Assert.True(result.IsError);
        Assert.Equal("Invitations.LinkConfiguration", result.FirstError.Code);
    }

    [Theory]
    [InlineData("https://app.test", "https://app.test/invitations/")]
    [InlineData("http://localhost:4000", "http://localhost:4000/invitations/")]
    [InlineData("http://localhost:3000", "http://localhost:3000/invitations/")]
    [InlineData("https://app.test/", "https://app.test/invitations/")]
    [InlineData("https://app.test/diploma/", "https://app.test/diploma/invitations/")]
    public void LinksPreserveTheConfiguredApplicationBasePath(string appUrl, string expectedPrefix)
    {
        // Arrange
        var generator = new InvitationLinkGenerator(Options.Create(new InvitationLinkOptions { PublicAppUrl = appUrl }));
        var id = Guid.CreateVersion7();

        // Act
        var url = generator.Create(id);
        var invalidId = generator.Create(Guid.Empty);

        // Assert
        Assert.False(url.IsError);
        Assert.Equal(expectedPrefix + id.ToString("D"), url.Value);
        Assert.True(invalidId.IsError);
        Assert.Equal("Invitations.LinkId", invalidId.FirstError.Code);
    }

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("/invitations")]
    [InlineData("https://user:password@app.test")]
    [InlineData("https://app.test?next=other")]
    [InlineData("https://app.test#fragment")]
    public void UnsafeOrAmbiguousApplicationUrlsAreRejected(string appUrl)
    {
        // Arrange
        // Inputs are provided by the test parameters or the shared fixture.

        // Act
        var valid = InvitationLinkOptions.IsValid(appUrl);

        // Assert
        Assert.False(valid);
    }
}
