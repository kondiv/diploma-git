using System.Security.Claims;
using DiplomaGit.Authentication;
using Microsoft.AspNetCore.Http;
using Xunit;

namespace DiplomaGit.UnitTests.Presentation.Authentication;

public sealed class ClaimsCurrentIdentityProviderTests
{
    [Fact]
    public void GetCurrentMapsIdentityFromValidatedPrincipal()
    {
        // Arrange
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
            [
                new Claim("iss", "https://identity.example/realms/diplomagit"),
                new Claim("sub", "subject-1"),
                new Claim("preferred_username", "username"),
                new Claim("email", "user@example.com"),
                new Claim("email_verified", "true")
            ],
            authenticationType: "Bearer"));
        var sut = CreateProvider(principal);

        // Act
        var result = sut.GetCurrent();

        // Assert
        Assert.False(result.IsError);
        Assert.Equal("https://identity.example/realms/diplomagit", result.Value.Issuer);
        Assert.Equal("subject-1", result.Value.Subject);
        Assert.Equal("username", result.Value.Username);
        Assert.Equal("user@example.com", result.Value.Email);
        Assert.True(result.Value.EmailVerified);
    }

    [Fact]
    public void GetCurrentRejectsUnauthenticatedPrincipal()
    {
        // Arrange
        var sut = CreateProvider(new ClaimsPrincipal(new ClaimsIdentity()));

        // Act
        var result = sut.GetCurrent();

        // Assert
        Assert.True(result.IsError);
        Assert.Equal("User.Unauthenticated", result.FirstError.Code);
    }

    [Fact]
    public void GetCurrentRejectsPrincipalWithMissingRequiredClaim()
    {
        // Arrange
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim("sub", "subject-1")],
            authenticationType: "Bearer"));
        var sut = CreateProvider(principal);

        // Act
        var result = sut.GetCurrent();

        // Assert
        Assert.True(result.IsError);
        Assert.Equal("User.MissingIdentityClaim", result.FirstError.Code);
    }

    private static ClaimsCurrentIdentityProvider CreateProvider(ClaimsPrincipal principal)
    {
        var contextAccessor = new HttpContextAccessor
        {
            HttpContext = new DefaultHttpContext { User = principal }
        };

        return new ClaimsCurrentIdentityProvider(contextAccessor);
    }
}
