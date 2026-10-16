using DiplomaGit.Application.Common.Errors;
using DiplomaGit.Application.Common.Interfaces;
using DiplomaGit.Application.Users.Interfaces;
using DiplomaGit.Application.Users.Models;
using DiplomaGit.Application.Users.Services;
using DiplomaGit.Application.Users.Validation;
using DiplomaGit.Domain.Users;
using ErrorOr;
using Moq;
using Xunit;

namespace DiplomaGit.UnitTests.Application.Users;

public sealed class CurrentUserProviderTests
{
    [Fact]
    public async Task GetAsyncCreatesLocalUserWhenIdentityIsNew()
    {
        // Arrange
        var identity = CreateIdentity();
        var identityProvider = CreateIdentityProvider(identity);
        var repository = new Mock<IUserRepository>(MockBehavior.Strict);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);
        User? addedUser = null;
        repository
            .Setup(repository => repository.GetByIdentityAsync(
                identity.Issuer,
                identity.Subject,
                true,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((User?)null);
        repository
            .Setup(repository => repository.Add(It.IsAny<User>()))
            .Callback<User>(user => addedUser = user);
        unitOfWork
            .Setup(unitOfWork => unitOfWork.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync((ErrorOr<Success>)Result.Success);
        var sut = CreateSut(identityProvider, repository, unitOfWork);

        // Act
        var result = await sut.GetAsync();

        // Assert
        Assert.False(result.IsError);
        Assert.Same(addedUser, result.Value);
        Assert.Equal("subject-1", result.Value.IdentitySubject);
        Assert.Equal("username", result.Value.DisplayName);
        unitOfWork.Verify(
            unitOfWork => unitOfWork.SaveChangesAsync(It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task GetAsyncSynchronizesIdentityProjectionWhenUserExists()
    {
        // Arrange
        var identity = CreateIdentity();
        var existingUser = User.Create(
            identity.Issuer,
            identity.Subject,
            "old-name",
            "Custom Display Name",
            "old@example.com",
            emailVerified: false);
        var identityProvider = CreateIdentityProvider(identity);
        var repository = new Mock<IUserRepository>(MockBehavior.Strict);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);
        repository
            .Setup(repository => repository.GetByIdentityAsync(
                identity.Issuer,
                identity.Subject,
                true,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(existingUser);
        unitOfWork
            .Setup(unitOfWork => unitOfWork.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync((ErrorOr<Success>)Result.Success);
        var sut = CreateSut(identityProvider, repository, unitOfWork);

        // Act
        var result = await sut.GetAsync();

        // Assert
        Assert.False(result.IsError);
        Assert.Equal("username", existingUser.Username);
        Assert.Equal("Custom Display Name", existingUser.DisplayName);
        Assert.Equal("user@example.com", existingUser.Email);
        Assert.True(existingUser.EmailVerified);
        unitOfWork.Verify(
            unitOfWork => unitOfWork.SaveChangesAsync(It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task GetAsyncDoesNotSaveWhenIdentityProjectionIsUnchanged()
    {
        // Arrange
        var identity = CreateIdentity();
        var existingUser = User.Create(
            identity.Issuer,
            identity.Subject,
            identity.Username,
            "Custom Display Name",
            identity.Email,
            identity.EmailVerified);
        var identityProvider = CreateIdentityProvider(identity);
        var repository = new Mock<IUserRepository>(MockBehavior.Strict);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);
        repository
            .Setup(repository => repository.GetByIdentityAsync(
                identity.Issuer,
                identity.Subject,
                true,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(existingUser);
        var sut = CreateSut(identityProvider, repository, unitOfWork);

        // Act
        var result = await sut.GetAsync();

        // Assert
        Assert.False(result.IsError);
        Assert.Same(existingUser, result.Value);
        unitOfWork.Verify(
            unitOfWork => unitOfWork.SaveChangesAsync(It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task GetAsyncLoadsCreatedUserWhenConcurrentInsertWins()
    {
        // Arrange
        var identity = CreateIdentity();
        var winner = User.Create(
            identity.Issuer,
            identity.Subject,
            identity.Username,
            identity.Username,
            identity.Email,
            identity.EmailVerified);
        var identityProvider = CreateIdentityProvider(identity);
        var repository = new Mock<IUserRepository>(MockBehavior.Strict);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);
        repository
            .SetupSequence(repository => repository.GetByIdentityAsync(
                identity.Issuer,
                identity.Subject,
                true,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((User?)null)
            .ReturnsAsync(winner);
        repository
            .Setup(repository => repository.Add(It.IsAny<User>()));
        unitOfWork
            .Setup(unitOfWork => unitOfWork.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync((ErrorOr<Success>)PersistenceErrors.UserProfileAlreadyExists);
        unitOfWork
            .Setup(unitOfWork => unitOfWork.ClearTrackedChanges());
        var sut = CreateSut(identityProvider, repository, unitOfWork);

        // Act
        var result = await sut.GetAsync();

        // Assert
        Assert.False(result.IsError);
        Assert.Same(winner, result.Value);
        unitOfWork.Verify(unitOfWork => unitOfWork.ClearTrackedChanges(), Times.Once);
    }

    private static CurrentUserProvider CreateSut(
        Mock<ICurrentIdentityProvider> identityProvider,
        Mock<IUserRepository> repository,
        Mock<IUnitOfWork> unitOfWork) => new(
        identityProvider.Object,
        repository.Object,
        unitOfWork.Object,
        new ExternalIdentityValidator());

    private static Mock<ICurrentIdentityProvider> CreateIdentityProvider(ExternalIdentity identity)
    {
        var identityProvider = new Mock<ICurrentIdentityProvider>(MockBehavior.Strict);
        identityProvider
            .Setup(provider => provider.GetCurrent())
            .Returns(identity);
        return identityProvider;
    }

    private static ExternalIdentity CreateIdentity() => new(
        "https://issuer.example/realm",
        "subject-1",
        "username",
        "user@example.com",
        EmailVerified: true);
}
