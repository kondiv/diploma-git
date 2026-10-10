using DiplomaGit.Application.Collaboration;
using DiplomaGit.Application.Common.Interfaces;
using DiplomaGit.Domain.Groups;
using DiplomaGit.Domain.Notifications;
using ErrorOr;
using Moq;
using Xunit;

namespace DiplomaGit.UnitTests.Application.Groups;

public sealed class InvitationCleanupServiceTests
{
    [Fact]
    public async Task CleanupDeletesExpiredInvitationsAndReadsExistingNotificationsInOneTransaction()
    {
        // Arrange
        var utcNow = new DateTime(2026, 10, 6, 0, 0, 0, DateTimeKind.Utc);
        var invitation = GroupInvitation.Create(
            Guid.NewGuid(), Guid.NewGuid(), "user@example.com", 1, utcNow.AddDays(-2));
        var recipientId = Guid.NewGuid();
        invitation.Bind(recipientId, "user@example.com");
        var notification = Notification.Create(
            recipientId, "GroupInvitation", invitation.Id, "Invitation", utcNow.AddDays(-2));
        var invitations = new Mock<IInvitationRepository>();
        var notifications = new Mock<INotificationRepository>();
        var transactions = new Mock<IUnitOfWork>();
        invitations.Setup(repository => repository.ListExpiredAsync(utcNow, 100, It.IsAny<CancellationToken>()))
            .ReturnsAsync([invitation]);
        notifications.Setup(repository => repository.GetNotificationAsync(
                recipientId, "GroupInvitation", invitation.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(notification);
        transactions.Setup(runner => runner.ExecuteAsync(
                It.IsAny<Func<Task<ErrorOr<int>>>>(), It.IsAny<CancellationToken>()))
            .Returns((Func<Task<ErrorOr<int>>> operation, CancellationToken _) => operation());
        var service = new InvitationCleanupService(
            invitations.Object, notifications.Object, transactions.Object, new FixedTimeProvider(utcNow));

        // Act
        var result = await service.DeleteExpiredAsync();

        // Assert
        Assert.Equal(1, result.Value);
        Assert.Equal(utcNow, notification.ReadAtUtc);
        invitations.Verify(repository => repository.Remove(invitation), Times.Once);
        notifications.Verify(repository => repository.Add(It.IsAny<Notification>()), Times.Never);
        transactions.Verify(runner => runner.ExecuteAsync(
            It.IsAny<Func<Task<ErrorOr<int>>>>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    private sealed class FixedTimeProvider(DateTime utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(utcNow);
    }
}
