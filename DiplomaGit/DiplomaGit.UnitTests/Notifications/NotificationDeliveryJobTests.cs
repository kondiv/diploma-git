using DiplomaGit.Application.Collaboration;
using DiplomaGit.Application.Common.Interfaces;
using DiplomaGit.Domain.Notifications;
using DiplomaGit.Notifications;
using ErrorOr;
using Microsoft.AspNetCore.SignalR;
using Moq;
using Quartz;
using Xunit;

namespace DiplomaGit.UnitTests.Notifications;

public sealed class NotificationDeliveryJobTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DeliveryFlagIsClearedOnlyAfterSuccessfulSending(bool failSending)
    {
        // Arrange
        var notification = Notification.Create(
            Guid.NewGuid(), "GroupInvitation", Guid.NewGuid(), "Invitation", DateTime.UtcNow);
        var repository = new Mock<INotificationRepository>();
        repository.Setup(value => value.ListPendingDeliveryAsync(100, It.IsAny<CancellationToken>()))
            .ReturnsAsync([notification]);
        var transactions = new Mock<IUnitOfWork>();
        transactions.Setup(value => value.ExecuteAsync(
                It.IsAny<Func<Task<ErrorOr<int>>>>(), It.IsAny<CancellationToken>()))
            .Returns((Func<Task<ErrorOr<int>>> operation, CancellationToken _) => operation());
        var client = new Mock<IClientProxy>();
        if (failSending)
        {
            client.Setup(value => value.SendCoreAsync(
                    "NotificationChanged", It.IsAny<object[]>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new IOException("Test transport failure"));
        }
        var clients = new Mock<IHubClients>();
        clients.Setup(value => value.Group(NotificationsHub.UserGroup(notification.UserId)))
            .Returns(client.Object);
        var hub = new Mock<IHubContext<NotificationsHub>>();
        hub.SetupGet(value => value.Clients).Returns(clients.Object);
        var job = new NotificationDeliveryJob(repository.Object, transactions.Object, hub.Object);
        var context = new Mock<IJobExecutionContext>();

        // Act
        var exception = await Record.ExceptionAsync(() => job.Execute(context.Object));

        // Assert
        if (failSending)
        {
            Assert.IsType<IOException>(exception);
            Assert.True(notification.PendingDelivery);
        }
        else
        {
            Assert.Null(exception);
            Assert.False(notification.PendingDelivery);
        }
        client.Verify(value => value.SendCoreAsync(
            "NotificationChanged", It.IsAny<object[]>(), It.IsAny<CancellationToken>()), Times.Once);
    }
}
