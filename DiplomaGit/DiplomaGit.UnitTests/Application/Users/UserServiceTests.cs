using DiplomaGit.Application.Common.Errors;
using DiplomaGit.Application.Common.Interfaces;
using DiplomaGit.Application.Users.Interfaces;
using DiplomaGit.Application.Users.Models;
using DiplomaGit.Application.Users.Services;
using DiplomaGit.Domain.Users;
using ErrorOr;
using Moq;
using Xunit;

namespace DiplomaGit.UnitTests.Application.Users;

public sealed class UserServiceTests
{
    [Fact]
    public async Task ChangeDisplayNameReturnsDomainRuleErrorForEmptyValue()
    {
        // Arrange
        var sut = CreateService(out var storage, out var unitOfWork);

        // Act
        var result = await sut.ChangeDisplayNameAsync("   ");

        // Assert
        Assert.True(result.IsError);
        Assert.Equal("User.InvalidDisplayName", result.FirstError.Code);
        storage.VerifyNoOtherCalls();
        unitOfWork.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task UploadAvatarRejectsContentWhoseSignatureDoesNotMatchMimeType()
    {
        // Arrange
        var sut = CreateService(out var storage, out var unitOfWork);

        // Act
        var result = await sut.UploadAvatarAsync([0x00, 0x01, 0x02], "image/png");

        // Assert
        Assert.True(result.IsError);
        Assert.Equal("User.UnsupportedAvatarFormat", result.FirstError.Code);
        storage.VerifyNoOtherCalls();
        unitOfWork.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task UploadAvatarDeletesNewObjectWhenDatabaseSaveFails()
    {
        // Arrange
        var sut = CreateService(out var storage, out var unitOfWork);
        string? uploadedKey = null;
        storage
            .Setup(storage => storage.UploadAsync(
                It.IsAny<string>(),
                It.IsAny<byte[]>(),
                "image/png",
                It.IsAny<CancellationToken>()))
            .Callback<string, byte[], string, CancellationToken>(
                (key, _, _, _) => uploadedKey = key)
            .ReturnsAsync((ErrorOr<Success>)Result.Success);
        unitOfWork
            .Setup(unitOfWork => unitOfWork.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync((ErrorOr<Success>)PersistenceErrors.ConcurrencyConflict);
        storage
            .Setup(storage => storage.DeleteAsync(
                It.IsAny<string>(),
                CancellationToken.None))
            .ReturnsAsync((ErrorOr<Success>)Result.Success);

        // Act
        var result = await sut.UploadAvatarAsync(
            [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A],
            "image/png");

        // Assert
        Assert.True(result.IsError);
        Assert.NotNull(uploadedKey);
        storage.Verify(
            storage => storage.DeleteAsync(uploadedKey, CancellationToken.None),
            Times.Once);
    }

    [Fact]
    public async Task DeleteAvatarWithoutExistingObjectIsIdempotent()
    {
        // Arrange
        var sut = CreateService(out var storage, out var unitOfWork);

        // Act
        var result = await sut.DeleteAvatarAsync();

        // Assert
        Assert.False(result.IsError);
        storage.VerifyNoOtherCalls();
        unitOfWork.VerifyNoOtherCalls();
    }

    private static UserService CreateService(
        out Mock<IAvatarStorage> storage,
        out Mock<IUnitOfWork> unitOfWork)
    {
        var user = User.Create(
            "https://issuer.example/realm",
            "subject-1",
            "username",
            "Display Name",
            "user@example.com",
            emailVerified: true);
        var currentUserProvider = new Mock<ICurrentUserProvider>(MockBehavior.Strict);
        var repository = new Mock<IUserRepository>(MockBehavior.Strict);
        storage = new Mock<IAvatarStorage>(MockBehavior.Strict);
        unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);

        currentUserProvider
            .Setup(provider => provider.GetAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync((ErrorOr<User>)user);

        return new UserService(
            currentUserProvider.Object,
            repository.Object,
            storage.Object,
            unitOfWork.Object);
    }
}
