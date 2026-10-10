using DiplomaGit.Domain.Groups;
using DiplomaGit.Domain.Notifications;
using Xunit;

namespace DiplomaGit.UnitTests.Domain.Groups;

public sealed class InvitationTests
{
    private static readonly DateTime Now = new(2026, 10, 5, 0, 0, 0, DateTimeKind.Utc);
    [Theory]
    [InlineData(1, 1)]
    [InlineData(3, 3)]
    [InlineData(2, 2)]
    [InlineData(14, 14)]
    [InlineData(7, 7)]
    [InlineData(30, 30)]
    public void ExpiryBoundaryPreventsAcceptance(int lifetime, int days)
    {
        // Arrange
        var invitation = GroupInvitation.Create(Guid.NewGuid(), Guid.NewGuid(), " Test@Example.com ", lifetime, Now);
        // Act
        var activeBeforeExpiry = invitation.IsActive(Now.AddDays(days).AddTicks(-1));
        var activeAtExpiry = invitation.IsActive(Now.AddDays(days));
        var statusAtExpiry = invitation.EffectiveStatus(Now.AddDays(days));
        var recordedException1 = Record.Exception(() => invitation.Accept(Guid.NewGuid(), "test@example.com", Now.AddDays(days)));

        // Assert
        Assert.Equal("test@example.com", invitation.NormalizedEmail);
        Assert.Equal(Now.AddDays(days), invitation.ExpiresAtUtc);
        Assert.True(activeBeforeExpiry);
        Assert.False(activeAtExpiry);
        Assert.Equal(InvitationStatus.Expired, statusAtExpiry);
        Assert.IsType<InvalidOperationException>(recordedException1);
    }

    [Fact]
    public void AcceptanceRequiresRecipientAndCannotBeRepeated()
    {
        // Arrange
        var admin = Guid.NewGuid();
        var recipient = Guid.NewGuid();
        var group = Group.Create("Group", admin);
        var invitation = GroupInvitation.Create(group.Id, admin, "user@example.com", null, Now);
        invitation.Bind(recipient, "USER@example.com");

        // Act
        var recordedException1 = Record.Exception(() => group.AcceptInvitation(invitation, Guid.NewGuid(), "user@example.com", Now));
        var recordedException2 = Record.Exception(() => group.AcceptInvitation(invitation, recipient, "other@example.com", Now));
        var memberCountAfterInvalidResponses = group.Members.Count;
        var member = group.AcceptInvitation(invitation, recipient, "user@example.com", Now);
        var recordedException3 = Record.Exception(() => group.AcceptInvitation(invitation, recipient, "user@example.com", Now));

        // Assert
        Assert.IsType<InvalidOperationException>(recordedException1);
        Assert.IsType<InvalidOperationException>(recordedException2);
        Assert.Equal(GroupRole.Member, member.Role);
        Assert.Equal(InvitationStatus.Accepted, invitation.Status);
        Assert.IsType<InvalidOperationException>(recordedException3);
        Assert.Equal(2, group.Members.Count);
        Assert.Equal(1, memberCountAfterInvalidResponses);
    }

    [Fact]
    public void NoMemberLimitAndWrongGroupCannotConsumeInvitation()
    {
        // Arrange
        var admin = Guid.NewGuid();
        var group = Group.Create("Group", admin);

        // Act
        for (var i = 0; i < 10; i++)
        {
            var invitation = GroupInvitation.Create(group.Id, admin, $"user{i}@example.com", 3, Now);
            group.AcceptInvitation(invitation, Guid.NewGuid(), $"user{i}@example.com", Now);
        }
        var membersAfterJoining = group.Members.Count;
        var foreign = GroupInvitation.Create(Guid.NewGuid(), admin, "user@example.com", 3, Now);
        var recordedException1 = Record.Exception(() => group.AcceptInvitation(foreign, Guid.NewGuid(), "user@example.com", Now));

        // Assert
        Assert.Equal(11, membersAfterJoining);
        Assert.IsType<InvalidOperationException>(recordedException1);
        Assert.Equal(InvitationStatus.Pending, foreign.Status);
    }

    [Fact]
    public void ResendingExpiredInvitationPreservesIdentityAndRestartsLifetime()
    {
        // Arrange
        var invitation = GroupInvitation.Create(Guid.NewGuid(), Guid.NewGuid(), "user@example.com", 1, Now);
        var id = invitation.Id;
        invitation.Expire(Now.AddDays(1));

        // Act
        invitation.Resend(3, Now.AddDays(2));
        invitation.Cancel(Now.AddDays(2));
        var recordedException1 = Record.Exception(() => invitation.Resend(1, Now.AddDays(2)));

        // Assert
        Assert.Equal(id, invitation.Id);
        Assert.Equal(Now.AddDays(5), invitation.ExpiresAtUtc);
        Assert.IsType<InvalidOperationException>(recordedException1);
    }

    [Fact]
    public void ReadStateIsIndependentFromDeliveryAndResendMakesNotificationUnread()
    {
        // Arrange
        var notification = Notification.Create(Guid.NewGuid(), "GroupInvitation", Guid.NewGuid(), "Invitation", Now);

        // Act
        notification.MarkDelivered();
        var readAtAfterDelivery = notification.ReadAtUtc;
        notification.MarkRead(Now.AddHours(1));
        var pendingAfterRead = notification.PendingDelivery;
        notification.Refresh("Resent", Now.AddHours(2));

        // Assert
        Assert.Null(notification.ReadAtUtc);
        Assert.Equal("Resent", notification.Title);
        Assert.Null(readAtAfterDelivery);
        Assert.True(pendingAfterRead);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(31)]
    [InlineData(int.MaxValue)]
    public void InvalidLifetimeCannotCreateOrModifyInvitation(int days)
    {
        // Arrange
        // Inputs are provided by the test parameters or the shared fixture.

        var invitation = GroupInvitation.Create(Guid.NewGuid(), Guid.NewGuid(), "user@example.com", null, Now);

        // Act
        var recordedException1 = Record.Exception(() => GroupInvitation.Create(Guid.NewGuid(), Guid.NewGuid(), "user@example.com", days, Now));

        var recordedException2 = Record.Exception(() => invitation.Resend(days, Now));

        // Assert
        Assert.IsType<ArgumentOutOfRangeException>(recordedException1);
        Assert.IsType<ArgumentOutOfRangeException>(recordedException2);
        Assert.Null(invitation.Lifetime);
        Assert.Null(invitation.ExpiresAtUtc);
    }
}
