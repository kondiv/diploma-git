using DiplomaGit.Application.Common.Errors;
using DiplomaGit.Application.Common.Interfaces;
using DiplomaGit.Application.Users.Errors;
using DiplomaGit.Application.Users.Interfaces;
using DiplomaGit.Domain.Users;
using DiplomaGit.Users;
using ErrorOr;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Quartz;
using Xunit;

namespace DiplomaGit.UnitTests.Users;

public sealed class AvatarDeletionJobTests
{
    [Fact]
    public async Task StorageFailureRetainsTaskAndNextRunRetriesIt()
    {
        // Arrange
        var pending = PendingAvatarDeletion.Create("users/test/avatars/avatar.png");
        var repository = new Mock<IAvatarDeletionRepository>(MockBehavior.Strict);
        repository.Setup(value => value.ListPendingAsync(100, It.IsAny<CancellationToken>()))
            .ReturnsAsync([pending]);
        repository.Setup(value => value.Remove(pending));
        var storage = new Mock<IAvatarStorage>(MockBehavior.Strict);
        storage.SetupSequence(value => value.DeleteAsync(pending.AvatarKey, It.IsAny<CancellationToken>()))
            .ReturnsAsync((ErrorOr<Success>)UserErrors.AvatarStorageUnavailable)
            .ReturnsAsync((ErrorOr<Success>)Result.Success);
        var unitOfWork = new Mock<IUnitOfWork>(MockBehavior.Strict);
        unitOfWork.Setup(value => value.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync((ErrorOr<Success>)Result.Success);
        var job = new AvatarDeletionJob(repository.Object, storage.Object, unitOfWork.Object,
            NullLogger<AvatarDeletionJob>.Instance);
        var context = Mock.Of<IJobExecutionContext>();

        // Act
        await job.Execute(context);
        var removedBeforeRetry = repository.Invocations.Count(value => value.Method.Name == "Remove");
        var savedBeforeRetry = unitOfWork.Invocations.Count;
        await job.Execute(context);

        // Assert
        Assert.Equal(0, removedBeforeRetry);
        Assert.Equal(0, savedBeforeRetry);
        storage.Verify(value => value.DeleteAsync(pending.AvatarKey, It.IsAny<CancellationToken>()), Times.Exactly(2));
        repository.Verify(value => value.Remove(pending), Times.Once);
        unitOfWork.Verify(value => value.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task DatabaseFailureAfterStorageDeletionAllowsIdempotentRetry()
    {
        // Arrange
        var pending = PendingAvatarDeletion.Create("users/test/avatars/avatar.png");
        var repository = new Mock<IAvatarDeletionRepository>();
        repository.Setup(value => value.ListPendingAsync(100, It.IsAny<CancellationToken>()))
            .ReturnsAsync([pending]);
        var storage = new Mock<IAvatarStorage>();
        storage.Setup(value => value.DeleteAsync(pending.AvatarKey, It.IsAny<CancellationToken>()))
            .ReturnsAsync((ErrorOr<Success>)Result.Success);
        var unitOfWork = new Mock<IUnitOfWork>();
        unitOfWork.SetupSequence(value => value.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync((ErrorOr<Success>)PersistenceErrors.SaveFailed)
            .ReturnsAsync((ErrorOr<Success>)Result.Success);
        var job = new AvatarDeletionJob(repository.Object, storage.Object, unitOfWork.Object,
            NullLogger<AvatarDeletionJob>.Instance);
        var context = Mock.Of<IJobExecutionContext>();

        // Act
        var error = await Record.ExceptionAsync(() => job.Execute(context));
        await job.Execute(context);

        // Assert
        Assert.IsType<JobExecutionException>(error);
        storage.Verify(value => value.DeleteAsync(pending.AvatarKey, It.IsAny<CancellationToken>()), Times.Exactly(2));
    }
}
