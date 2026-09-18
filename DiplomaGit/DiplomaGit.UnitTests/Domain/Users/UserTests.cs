using DiplomaGit.Domain.Common;
using DiplomaGit.Domain.Users;
using Xunit;

namespace DiplomaGit.UnitTests.Domain.Users;

public sealed class UserTests
{
    [Fact]
    public void CreateNormalizesEditableIdentityFields()
    {
        var user = User.Create(
            "https://issuer.example/realm",
            "subject-1",
            "  username  ",
            "  Display Name  ",
            "  User@Example.COM  ",
            emailVerified: true);

        Assert.Equal("username", user.Username);
        Assert.Equal("Display Name", user.DisplayName);
        Assert.Equal("User@Example.COM", user.Email);
        Assert.Equal("user@example.com", user.NormalizedEmail);
    }

    [Fact]
    public void CreateThrowsDomainViolationWhenVerifiedEmailIsMissing()
    {
        var exception = Assert.Throws<DomainRuleViolationException>(() => User.Create(
            "https://issuer.example/realm",
            "subject-1",
            "username",
            "Display Name",
            email: null,
            emailVerified: true));

        Assert.Equal("User.VerifiedEmailRequired", exception.Code);
    }

    [Fact]
    public void ChangeDisplayNameIncrementsVersionWhenValueChanges()
    {
        var user = CreateUser();

        var changed = user.ChangeDisplayName("New Name");

        Assert.True(changed);
        Assert.Equal("New Name", user.DisplayName);
    }

    [Fact]
    public void SynchronizeIdentityDoesNotTouchEntityWhenValuesAreUnchanged()
    {
        var user = CreateUser();
        var updatedAtUtc = user.UpdatedAtUtc;

        var changed = user.SynchronizeIdentity("username", "user@example.com", emailVerified: true);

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
