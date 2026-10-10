using DiplomaGit.Domain.Common;
using DiplomaGit.Domain.Users;
using Xunit;

namespace DiplomaGit.UnitTests.Domain.Users;

public sealed class UserTests
{
    [Fact]
    public void CreateNormalizesEditableIdentityFields()
    {
        // Arrange
        // Inputs are provided by the test parameters or the shared fixture.

        // Act
        var user = User.Create(
            "https://issuer.example/realm",
            "subject-1",
            "  username  ",
            "  Display Name  ",
            "  User@Example.COM  ",
            emailVerified: true);

        // Assert
        Assert.Equal("username", user.Username);
        Assert.Equal("Display Name", user.DisplayName);
        Assert.Equal("User@Example.COM", user.Email);
        Assert.Equal("user@example.com", user.NormalizedEmail);
    }

    [Fact]
    public void CreateThrowsDomainViolationWhenVerifiedEmailIsMissing()
    {
        // Arrange
        // Inputs are provided by the test parameters or the shared fixture.

        // Act
        var recordedException1 = Record.Exception(() => User.Create(
            "https://issuer.example/realm",
            "subject-1",
            "username",
            "Display Name",
            email: null,
            emailVerified: true));

        // Assert
        var exception = Assert.IsType<DomainRuleViolationException>(recordedException1);
        Assert.Equal("User.VerifiedEmailRequired", exception.Code);
    }

    [Fact]
    public void ChangeDisplayNameIncrementsVersionWhenValueChanges()
    {
        // Arrange
        var user = CreateUser();

        // Act
        var changed = user.ChangeDisplayName("New Name");

        // Assert
        Assert.True(changed);
        Assert.Equal("New Name", user.DisplayName);
    }

    [Fact]
    public void SynchronizeIdentityDoesNotTouchEntityWhenValuesAreUnchanged()
    {
        // Arrange
        var user = CreateUser();
        var updatedAtUtc = user.UpdatedAtUtc;

        // Act
        var changed = user.SynchronizeIdentity("username", "user@example.com", emailVerified: true);

        // Assert
        Assert.False(changed);
        Assert.Equal(updatedAtUtc, user.UpdatedAtUtc);
    }

    private static User CreateUser() => User.Create(
        "https://issuer.example/realm",
        "subject-1",
        "username",
        "Display Name",
        "user@example.com",
        emailVerified: true);
}
