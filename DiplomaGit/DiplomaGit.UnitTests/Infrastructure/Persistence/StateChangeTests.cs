using DiplomaGit.Domain.Documents;
using DiplomaGit.Domain.Common;
using DiplomaGit.Domain.Groups;
using DiplomaGit.Domain.Users;
using DiplomaGit.Infrastructure.Persistence;
using DiplomaGit.Notifications;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Moq;
using Quartz;
using Xunit;

namespace DiplomaGit.UnitTests.Infrastructure.Persistence;

public sealed class StateChangeTests
{
    private static readonly string[] DeliveryIndexProperties = ["DueAtUtc", "Id"];
    private readonly User _admin = NewUser("admin");
    private readonly User _member = NewUser("member");
    private readonly User _recipient = NewUser("recipient");

    [Theory]
    [InlineData(false, "resolve")]
    [InlineData(true, "resolve")]
    [InlineData(false, "reopen")]
    [InlineData(true, "reopen")]
    [InlineData(false, "reply")]
    [InlineData(true, "reply")]
    [InlineData(false, "hide")]
    public async Task DiscussionChangesCreateOneDurableInvalidation(bool personal, string action)
    {
        // Arrange
        var group = Group.Create("Group", _admin.Id);
        group.AddMember(_admin.Id, _member.Id);
        var document = personal ? Document.CreateDraft("Document", _admin.Id, null)
            : Document.CreateGroupDraft("Document", group.Id, _admin.Id, null);
        var comment = DocumentComment.Create(document.Id, _admin.Id, new string('a', 64), Guid.CreateVersion7(),
            0, 4, new string('b', 64), "тест", "Замечание", DateTime.UtcNow);
        if (action == "reopen") comment.Resolve(_admin.Id, DateTime.UtcNow);
        var context = Context(group);
        context.Setup(x => x.Set<Document>()).Returns(AsyncQuerySet.Create(new[] { document }).Object);
        context.Setup(x => x.Set<DocumentUserAccess>()).Returns(AsyncQuerySet.Create(new[] {
            DocumentUserAccess.Create(_member.Id, document.Id, DocumentAccessLevel.View)
        }).Object);
        using var db = context.Object;
        db.Attach(comment);

        // Act
        switch (action)
        {
            case "resolve": comment.Resolve(_member.Id, DateTime.UtcNow); break;
            case "reopen": comment.Reopen(DateTime.UtcNow); break;
            case "hide": comment.Delete(_admin.Id, DateTime.UtcNow); break;
            case "reply":
                db.Add(DocumentCommentReply.Create(document.Id, comment.Id, _member.Id,
                    Guid.CreateVersion7(), "Ответ", DateTime.UtcNow));
                break;
        }
        var changes = await StateChangeCapture.CaptureAsync(db, default);

        // Assert
        var change = Assert.Single(changes);
        Assert.Equal("DocumentComment", change.Kind);
        Assert.Equal(document.Id, change.DocumentId);
        Assert.Equal(document.GroupId, change.GroupId);
        Assert.Equal(new[] { _admin.Id, _member.Id }.Order(), change.Recipients.Order());
        Assert.DoesNotContain(_recipient.Id, change.Recipients);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DiscussionDeliveryRechecksAccessAndDoesNotSendToRevokedReader(bool personal)
    {
        // Arrange
        var group = Group.Create("Group", _admin.Id);
        group.AddMember(_admin.Id, _member.Id);
        group.ChangeMemberRole(_admin.Id, _member.Id, GroupRole.Reviewer);
        var document = personal ? Document.CreateDraft("Document", _admin.Id, null)
            : Document.CreateGroupDraft("Document", group.Id, _admin.Id, null);
        var change = StateChange.Create(document.GroupId, "DocumentComment",
            [_admin.Id, _member.Id, _recipient.Id], DateTime.UtcNow, documentId: document.Id);
        var context = Context(group);
        context.Setup(x => x.Set<Document>()).Returns(AsyncQuerySet.Create(new[] { document }).Object);
        context.Setup(x => x.Set<DocumentUserAccess>()).Returns(AsyncQuerySet.Create(new[] {
            DocumentUserAccess.Create(_member.Id, document.Id, DocumentAccessLevel.View)
        }).Object);
        var set = AsyncQuerySet.Create(new[] { change });
        context.Setup(x => x.Set<StateChange>()).Returns(set.Object);
        context.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        var clients = new Mock<IHubClients>();
        var client = new Mock<IClientProxy>();
        clients.Setup(x => x.Group(It.IsAny<string>())).Returns(client.Object);
        var hub = new Mock<IHubContext<NotificationsHub>>();
        hub.SetupGet(x => x.Clients).Returns(clients.Object);
        using var db = context.Object;

        // Act
        await new StateChangeDeliveryJob(db, hub.Object, TimeProvider.System).Execute(Mock.Of<IJobExecutionContext>());

        // Assert
        clients.Verify(x => x.Group(NotificationsHub.UserGroup(_admin.Id)), Times.Once);
        clients.Verify(x => x.Group(NotificationsHub.UserGroup(_member.Id)), Times.Once);
        clients.Verify(x => x.Group(NotificationsHub.UserGroup(_recipient.Id)), Times.Never);
        client.Verify(x => x.SendCoreAsync("StateChanged", It.Is<object[]>(args =>
            ((StateChangedEvent)args[0]).Kind == "DocumentComment"), It.IsAny<CancellationToken>()), Times.Exactly(2));
        set.Verify(x => x.Remove(change), Times.Once);
    }

    [Theory]
    [InlineData("request")]
    [InlineData("accept")]
    [InlineData("reject")]
    [InlineData("cancel")]
    [InlineData("remove")]
    [InlineData("visibility")]
    [InlineData("role")]
    [InlineData("rename")]
    [InlineData("delete")]
    public async Task GroupChangesInvalidateCurrentAndEvictedMembers(string action)
    {
        // Arrange
        var group = Group.Create("Group", _admin.Id);
        group.AddMember(_admin.Id, _member.Id);
        if (action is "accept" or "reject" or "cancel" or "remove") group.RequestAdminTransfer(_admin.Id, _member.Id);
        using var db = Context(group).Object;
        db.Attach(group);
        // Act
        switch (action)
        {
            case "request": group.RequestAdminTransfer(_admin.Id, _member.Id); break;
            case "accept": group.AcceptAdminTransfer(_member.Id); break;
            case "reject": group.RejectAdminTransfer(_member.Id); break;
            case "cancel": group.CancelAdminTransfer(_admin.Id); break;
            case "remove": group.RemoveMember(_admin.Id, _member.Id); break;
            case "visibility": group.SetMemberDocumentVisibility(_admin.Id, true); break;
            case "role": group.ChangeMemberRole(_admin.Id, _member.Id, GroupRole.Manager); break;
            case "rename": group.Rename(_admin.Id, "Renamed"); break;
            case "delete": db.Remove(group); break;
        }
        var changes = await StateChangeCapture.CaptureAsync(db, default);
        // Assert
        var change = Assert.Single(changes);
        Assert.Equal("Group", change.Kind);
        Assert.Contains(_admin.Id, change.Recipients);
        Assert.Contains(_member.Id, change.Recipients);
        Assert.Equal(_admin.Id, group.CreatedByUserId);
        if (action == "accept")
        {
            Assert.Equal(_member.Id, group.AdminUserId);
            Assert.All(group.Members, member => Assert.Equal(GroupRole.Member, member.Role));
        }
        if (action == "remove") Assert.Null(group.PendingAdminUserId);
    }

    [Theory]
    [InlineData(EntityState.Added)]
    [InlineData(EntityState.Modified)]
    [InlineData(EntityState.Deleted)]
    public async Task DocumentChangesReachMembersButNeverAnExcludedUser(EntityState state)
    {
        // Arrange
        var group = Group.Create("Private group", _admin.Id);
        group.AddMember(_admin.Id, _member.Id);
        using var db = Context(group).Object;
        var document = Document.CreateGroupDraft("Private title", group.Id, _admin.Id, null);
        db.Entry(document).State = state;
        // Act
        var changes = await StateChangeCapture.CaptureAsync(db, default);
        // Assert
        var change = Assert.Single(changes);
        Assert.Equal("Document", change.Kind);
        Assert.Equal(new[] { _admin.Id, _member.Id }.Order(), change.Recipients.Order());
        Assert.DoesNotContain(_recipient.Id, change.Recipients);
    }

    [Theory]
    [InlineData("send")]
    [InlineData("resend")]
    [InlineData("accept")]
    [InlineData("reject")]
    [InlineData("cancel")]
    [InlineData("delete")]
    public async Task InvitationChangesTargetManagersAndVerifiedRecipientWithoutNewResultNotifications(string action)
    {
        // Arrange
        var group = Group.Create("Group", _admin.Id);
        group.AddMember(_admin.Id, _member.Id);
        var invitation = GroupInvitation.Create(group.Id, _admin.Id, _recipient.Email!, 3, DateTime.UtcNow);
        invitation.Bind(_recipient.Id, _recipient.Email!);
        using var db = Context(group).Object;
        db.Attach(invitation);
        // Act
        switch (action)
        {
            case "send": db.Entry(invitation).State = EntityState.Added; break;
            case "resend": invitation.Resend(10, DateTime.UtcNow); break;
            case "accept": invitation.Accept(_recipient.Id, _recipient.Email!, DateTime.UtcNow); break;
            case "reject": invitation.Reject(_recipient.Id, _recipient.Email!, DateTime.UtcNow); break;
            case "cancel": invitation.Cancel(DateTime.UtcNow); break;
            case "delete": db.Entry(invitation).State = EntityState.Deleted; break;
        }
        var changes = await StateChangeCapture.CaptureAsync(db, default);
        // Assert
        var immediate = Assert.Single(changes, x => x.InvitationId == null);
        Assert.Equal("Invitation", immediate.Kind);
        Assert.Equal(new[] { _admin.Id, _recipient.Id }.Order(), immediate.Recipients.Order());
        Assert.DoesNotContain(_member.Id, immediate.Recipients);
        Assert.Empty(db.ChangeTracker.Entries<DiplomaGit.Domain.Notifications.Notification>());
        if (action is "send" or "resend")
        {
            var scheduled = Assert.Single(changes, x => x.InvitationId != null);
            Assert.Equal(invitation.ExpiresAtUtc, scheduled.DueAtUtc);
        }
        else Assert.Single(changes);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OutboxIsRetriedAfterTransportFailureAndOnlyAcknowledgedAfterSending(bool fail)
    {
        // Arrange
        var group = Group.Create("Group", _admin.Id);
        var change = StateChange.Create(group.Id, "Group", [_admin.Id], DateTime.UtcNow);
        var context = Context(group);
        var set = AsyncQuerySet.Create(new[] { change });
        context.Setup(x => x.Set<StateChange>()).Returns(set.Object);
        context.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        var client = new Mock<IClientProxy>();
        if (fail) client.Setup(x => x.SendCoreAsync("StateChanged", It.IsAny<object[]>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new IOException("Unavailable"));
        var clients = new Mock<IHubClients>();
        clients.Setup(x => x.Group(NotificationsHub.UserGroup(_admin.Id))).Returns(client.Object);
        var hub = new Mock<IHubContext<NotificationsHub>>();
        hub.SetupGet(x => x.Clients).Returns(clients.Object);
        var job = new StateChangeDeliveryJob(context.Object, hub.Object, TimeProvider.System);
        // Act
        var error = await Record.ExceptionAsync(() => job.Execute(Mock.Of<IJobExecutionContext>()));
        // Assert
        if (fail) Assert.IsType<IOException>(error); else Assert.Null(error);
        set.Verify(x => x.Remove(change), fail ? Times.Never() : Times.Once());
        context.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), fail ? Times.Never() : Times.Once());
        context.Object.Dispose();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExpiryUsesCurrentDeadlineAndCurrentManagersBeforeCleanup(bool extended)
    {
        // Arrange
        var group = Group.Create("Group", _admin.Id);
        group.AddMember(_admin.Id, _member.Id);
        group.ChangeMemberRole(_admin.Id, _member.Id, GroupRole.Manager);
        var invitation = GroupInvitation.Create(group.Id, _admin.Id, _recipient.Email!, 1, DateTime.UtcNow.AddDays(-2));
        invitation.Bind(_recipient.Id, _recipient.Email!);
        var marker = StateChange.Create(group.Id, "Invitation", [], DateTime.UtcNow.AddDays(-2), invitation.ExpiresAtUtc, invitation.Id);
        if (extended) invitation.Resend(10, DateTime.UtcNow);
        var context = Context(group);
        context.Setup(x => x.Set<GroupInvitation>()).Returns(AsyncQuerySet.Create(new[] { invitation }).Object);
        var set = AsyncQuerySet.Create(new[] { marker });
        context.Setup(x => x.Set<StateChange>()).Returns(set.Object);
        context.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        var client = new Mock<IClientProxy>();
        var clients = new Mock<IHubClients>();
        clients.Setup(x => x.Group(It.IsAny<string>())).Returns(client.Object);
        var hub = new Mock<IHubContext<NotificationsHub>>();
        hub.SetupGet(x => x.Clients).Returns(clients.Object);
        var job = new StateChangeDeliveryJob(context.Object, hub.Object, TimeProvider.System);
        // Act
        await job.Execute(Mock.Of<IJobExecutionContext>());
        // Assert
        foreach (var user in new[] { _admin, _member, _recipient })
            clients.Verify(x => x.Group(NotificationsHub.UserGroup(user.Id)), extended ? Times.Never() : Times.Once());
        set.Verify(x => x.Remove(marker), Times.Once());
        Assert.Equal(InvitationStatus.Pending, invitation.Status); // No minute cleanup was run.
        context.Object.Dispose();
    }

    [Fact]
    public void OutboxSchemaRetainsDeletionEventsAndIndexesDeliveryOrder()
    {
        // Arrange
        using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=localhost;Database=model-only;Username=test;Password=test").Options);
        // Act
        var model = db.Model.FindEntityType(typeof(StateChange))!;
        var change = StateChange.Create(Guid.CreateVersion7(), "Group", [_admin.Id], DateTime.UtcNow);
        var mappedId = db.Entry(change).Property(nameof(Entity.Id)).CurrentValue;
        var script = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "MigrationScripts", "20261017_224842_state_changes.sql"));
        // Assert
        Assert.IsAssignableFrom<Entity>(change);
        Assert.NotEqual(Guid.Empty, change.Id);
        Assert.Equal(change.Id, mappedId);
        Assert.Equal(nameof(Entity.Id), Assert.Single(model.FindPrimaryKey()!.Properties).Name);
        Assert.Equal(typeof(Entity), model.FindProperty(nameof(Entity.Id))!.PropertyInfo!.DeclaringType);
        Assert.Empty(model.GetForeignKeys());
        Assert.True(model.FindProperty("xmin")!.IsConcurrencyToken);
        Assert.Contains(model.GetIndexes(), x => x.Properties.Select(p => p.Name).SequenceEqual(DeliveryIndexProperties));
        Assert.Contains("INSERT INTO state_changes", script);
        Assert.Contains("WHERE status = 'Pending' AND expires_at_utc IS NOT NULL", script);
    }

    [Fact]
    public async Task AutosavingContentDoesNotFloodTheListWithInvalidations()
    {
        // Arrange
        var group = Group.Create("Group", _admin.Id);
        using var db = Context(group).Object;
        var document = Document.CreateGroupDraft("Document", group.Id, _admin.Id, null);
        db.Attach(document);
        // Act
        db.Entry(document).Property(x => x.ContentJson).CurrentValue = "{\"blocks\":[]}";
        var contentChanges = await StateChangeCapture.CaptureAsync(db, default);
        document.Rename("Renamed");
        var renamedChanges = await StateChangeCapture.CaptureAsync(db, default);
        // Assert
        Assert.Empty(contentChanges);
        Assert.Equal("Document", Assert.Single(renamedChanges).Kind);
    }

    private Mock<AppDbContext> Context(Group group)
    {
        var context = new Mock<AppDbContext>(new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=localhost;Database=model-only;Username=test;Password=test").Options) { CallBase = true };
        context.Setup(x => x.Set<Group>()).Returns(AsyncQuerySet.Create(new[] { group }).Object);
        context.Setup(x => x.Set<GroupMember>()).Returns(AsyncQuerySet.Create(group.Members.ToArray()).Object);
        context.Setup(x => x.Set<User>()).Returns(AsyncQuerySet.Create(new[] { _admin, _member, _recipient }).Object);
        context.Setup(x => x.Set<GroupInvitation>()).Returns(AsyncQuerySet.Create(Array.Empty<GroupInvitation>()).Object);
        return context;
    }

    private static User NewUser(string name) => User.Create("issuer", name, name, name, $"{name}@example.com", true);
}
