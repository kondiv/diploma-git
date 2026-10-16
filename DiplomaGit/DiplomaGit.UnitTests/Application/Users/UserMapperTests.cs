using DiplomaGit.Application.Users.Mappings;
using DiplomaGit.Domain.Users;
using Xunit;

namespace DiplomaGit.UnitTests.Application.Users;

public sealed class UserMapperTests
{
    [Fact]
    public void ToCurrentProfileMapsUserAndCalculatesAvatarVersion()
    {
        // Arrange
        var user = User.Create(
            "https://issuer.example/realm",
            "subject-1",
            "username",
            "Display Name",
            "user@example.com",
            emailVerified: true);
        user.SetAvatar("users/user-id/avatars/avatar.png");

        // Act
        var profile = UserMapper.ToCurrentProfile(user);

        // Assert
        Assert.Equal(user.Id, profile.Id);
        Assert.Equal(user.Username, profile.Username);
        Assert.Equal(user.DisplayName, profile.DisplayName);
        Assert.Equal(user.Email, profile.Email);
        Assert.Equal(user.EmailVerified, profile.EmailVerified);
        Assert.NotNull(profile.AvatarVersion);
    }

    [Fact]
    public void ToCurrentResponseUsesProvidedAvatarUrl()
    {
        // Arrange
        var user = User.Create(
            "https://issuer.example/realm",
            "subject-1",
            "username",
            "Display Name",
            "user@example.com",
            emailVerified: true);
        var profile = UserMapper.ToCurrentProfile(user);

        // Act
        var response = UserMapper.ToCurrentResponse(profile, "/api/v1/users/id/avatar?v=1");

        // Assert
        Assert.Equal(profile.Id, response.Id);
        Assert.Equal(profile.DisplayName, response.DisplayName);
        Assert.Equal("/api/v1/users/id/avatar?v=1", response.AvatarUrl);
    }
}
