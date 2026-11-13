using DiplomaGit.Application.Collaboration;
using DiplomaGit.Application.Common.Interfaces;
using DiplomaGit.Application.Documents;
using DiplomaGit.Application.Contracts.Documents.Requests;
using DiplomaGit.Application.Contracts.Documents.Responses;
using DiplomaGit.Application.Groups;
using DiplomaGit.Application.Users.Interfaces;
using DiplomaGit.Domain.Documents;
using DiplomaGit.Domain.Groups;
using DiplomaGit.Domain.Notifications;
using DiplomaGit.Domain.Users;
using ErrorOr;
using Moq;
using Xunit;

namespace DiplomaGit.UnitTests.Application.Documents;

public sealed class DocumentCommentServiceTests
{
    [Theory]
    [InlineData(GroupRole.Manager, false, false, true)]
    [InlineData(GroupRole.Reviewer, false, false, true)]
    [InlineData(GroupRole.Member, true, false, true)]
    [InlineData(GroupRole.Member, false, false, false)]
    [InlineData(GroupRole.Member, false, true, false)]
    public async Task GroupDiscussionStatusUsesRoleRatherThanDocumentOwnership(
        GroupRole role, bool isAdmin, bool ownsDocument, bool allowed)
    {
        // Arrange
        var user = User.Create("issuer", "moderator", "moderator", "Участник", null, false);
        var adminId = isAdmin ? user.Id : Guid.CreateVersion7();
        var group = Group.Create("Группа", adminId);
        if (!isAdmin)
        {
            group.AddMember(adminId, user.Id);
            group.ChangeMemberRole(adminId, user.Id, role);
        }
        // Even read access to all group documents must not grant moderation rights.
        group.SetMemberDocumentVisibility(adminId, true);
        var document = Document.CreateGroupDraft("Работа", group.Id,
            ownsDocument ? user.Id : adminId, null);
        var authorId = Guid.CreateVersion7();
        var comment = DocumentComment.Create(document.Id, authorId, new string('a', 64), Guid.CreateVersion7(),
            0, 4, new string('b', 64), "тест", "Замечание", DateTime.UtcNow);
        var current = new Mock<ICurrentUserProvider>();
        var documents = new Mock<IDocumentRepository>();
        var comments = new Mock<IDocumentCommentRepository>();
        var groups = new Mock<IGroupRepository>();
        var notifications = new Mock<INotificationRepository>();
        var work = new Mock<IUnitOfWork>();
        current.Setup(x => x.GetAsync(It.IsAny<CancellationToken>())).ReturnsAsync((ErrorOr<User>)user);
        documents.Setup(x => x.GetAsync(document.Id, false, It.IsAny<CancellationToken>())).ReturnsAsync(document);
        groups.Setup(x => x.GetAsync(group.Id, user.Id, false, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new GroupContext(user.Id, group));
        comments.Setup(x => x.GetAsync(document.Id, comment.Id, true, It.IsAny<CancellationToken>())).ReturnsAsync(comment);
        comments.Setup(x => x.GetAuthorNameAsync(authorId, It.IsAny<CancellationToken>())).ReturnsAsync("Автор");
        work.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync((ErrorOr<Success>)Result.Success);
        var service = new DocumentCommentService(current.Object, documents.Object, comments.Object, groups.Object,
            Mock.Of<IDocumentFileStorage>(), Mock.Of<IDocumentContentCodec>(), notifications.Object, work.Object, TimeProvider.System);

        // Act
        var resolved = await service.ResolveAsync(document.Id, comment.Id);
        var statusAfterResolve = comment.Status;
        if (!allowed)
            comment.Resolve(authorId, DateTime.UtcNow);
        var reopened = await service.ReopenAsync(document.Id, comment.Id);

        // Assert
        if (allowed)
        {
            Assert.False(resolved.IsError);
            Assert.Equal(DocumentCommentStatus.Resolved, resolved.Value.Status);
            Assert.Equal(user.Id, resolved.Value.ResolvedByUserId);
            Assert.NotNull(resolved.Value.ResolvedAtUtc);
            notifications.Verify(x => x.Add(It.Is<Notification>(n => n.UserId == authorId && n.ReferenceId == comment.Id)), Times.Once);
        }
        else
        {
            Assert.Equal(DocumentCommentErrors.Forbidden, resolved.FirstError);
            Assert.Equal(DocumentCommentStatus.Open, statusAfterResolve);
            notifications.Verify(x => x.Add(It.IsAny<Notification>()), Times.Never);
        }

        if (allowed)
        {
            Assert.False(reopened.IsError);
            Assert.Equal(DocumentCommentStatus.Open, reopened.Value.Status);
            Assert.Null(reopened.Value.ResolvedByUserId);
            Assert.Null(reopened.Value.ResolvedAtUtc);
        }
        else
        {
            Assert.Equal(DocumentCommentErrors.Forbidden, reopened.FirstError);
            Assert.Equal(DocumentCommentStatus.Resolved, comment.Status);
        }
        work.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), allowed ? Times.Exactly(2) : Times.Never());
    }

    [Fact]
    public async Task ReplyUsesCurrentAuthorReopensOnceAndRetainsRequestForRetry()
    {
        // Arrange
        var author = User.Create("issuer", "author", "author", "Автор", null, false);
        var document = Document.CreateDraft("Работа", author.Id, null);
        var root = DocumentComment.Create(document.Id, author.Id, new string('a', 64), Guid.CreateVersion7(),
            0, 4, new string('b', 64), "тест", "Замечание", DateTime.UtcNow);
        root.Resolve(author.Id, DateTime.UtcNow);
        var current = new Mock<ICurrentUserProvider>();
        var documents = new Mock<IDocumentRepository>();
        var comments = new Mock<IDocumentCommentRepository>();
        var work = new Mock<IUnitOfWork>();
        var request = new CreateCommentReplyRequest(Guid.CreateVersion7(), " Ответ ");
        DocumentCommentReply? stored = null;
        current.Setup(x => x.GetAsync(It.IsAny<CancellationToken>())).ReturnsAsync((ErrorOr<User>)author);
        documents.Setup(x => x.GetAsync(document.Id, false, It.IsAny<CancellationToken>())).ReturnsAsync(document);
        comments.Setup(x => x.GetAsync(document.Id, root.Id, true, It.IsAny<CancellationToken>())).ReturnsAsync(root);
        comments.Setup(x => x.FindReplyAsync(document.Id, root.Id, author.Id, request.RequestId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => stored);
        comments.Setup(x => x.AddReply(It.IsAny<DocumentCommentReply>())).Callback<DocumentCommentReply>(reply => stored = reply);
        work.Setup(x => x.ExecuteAsync(It.IsAny<Func<Task<ErrorOr<CommentReplyResponse>>>>(), It.IsAny<CancellationToken>()))
            .Returns((Func<Task<ErrorOr<CommentReplyResponse>>> operation, CancellationToken _) => operation());
        var service = CreateService(current, documents, comments, work);
        // Act
        var first = await service.ReplyAsync(document.Id, root.Id, request);
        var firstStatus = root.Status;
        root.Resolve(author.Id, DateTime.UtcNow);
        var retry = await service.ReplyAsync(document.Id, root.Id, request);
        // Simulate a soft-deleted reply loaded from the earlier schema.
        typeof(DocumentCommentReply).GetProperty(nameof(DocumentCommentReply.DeletedAtUtc))!.SetValue(stored, DateTime.UtcNow);
        var hiddenRetry = await service.ReplyAsync(document.Id, root.Id, request);
        // Assert
        Assert.False(first.IsError);
        Assert.Equal(author.Id, first.Value.AuthorUserId);
        Assert.Equal("Ответ", first.Value.Text);
        Assert.Equal(DocumentCommentStatus.Open, firstStatus);
        Assert.Equal(first.Value.Id, retry.Value.Id);
        Assert.Equal(stored!.CreatedAtUtc, stored.UpdatedAtUtc);
        Assert.True(hiddenRetry.Value.IsDeleted);
        Assert.Empty(hiddenRetry.Value.Text);
        Assert.Equal(DocumentCommentStatus.Resolved, root.Status);
        comments.Verify(x => x.AddReply(It.IsAny<DocumentCommentReply>()), Times.Once);
    }

    [Theory]
    [InlineData(false, true, false, "DocumentComments.Forbidden")]
    [InlineData(true, false, false, "DocumentComments.NotFound")]
    [InlineData(false, true, true, "DocumentComments.Forbidden")]
    public async Task ReplyRequiresCommentPermissionAndMatchingDocument(bool canComment, bool matchesDocument, bool groupDocument, string expected)
    {
        // Arrange
        var user = User.Create("issuer", "reader", "reader", "Читатель", null, false);
        var ownerId = Guid.CreateVersion7();
        var group = Group.Create("Группа", ownerId);
        group.AddMember(ownerId, user.Id);
        group.SetMemberDocumentVisibility(ownerId, true);
        var document = groupDocument ? Document.CreateGroupDraft("Работа", group.Id, ownerId, null)
            : Document.CreateDraft("Работа", ownerId, null);
        var root = DocumentComment.Create(document.Id, user.Id, new string('a', 64), Guid.CreateVersion7(),
            0, 4, new string('b', 64), "тест", "Замечание", DateTime.UtcNow);
        var current = new Mock<ICurrentUserProvider>();
        var documents = new Mock<IDocumentRepository>();
        var comments = new Mock<IDocumentCommentRepository>();
        var work = new Mock<IUnitOfWork>();
        var groups = new Mock<IGroupRepository>();
        groups.Setup(x => x.GetAsync(group.Id, user.Id, false, It.IsAny<CancellationToken>())).ReturnsAsync(new GroupContext(user.Id, group));
        current.Setup(x => x.GetAsync(It.IsAny<CancellationToken>())).ReturnsAsync((ErrorOr<User>)user);
        documents.Setup(x => x.GetAsync(document.Id, false, It.IsAny<CancellationToken>())).ReturnsAsync(document);
        documents.Setup(x => x.HasUserAccessAsync(document.Id, user.Id, null, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        documents.Setup(x => x.HasUserAccessAsync(document.Id, user.Id, DocumentAccessLevel.Comment, It.IsAny<CancellationToken>())).ReturnsAsync(canComment);
        comments.Setup(x => x.GetAsync(document.Id, root.Id, true, It.IsAny<CancellationToken>())).ReturnsAsync(matchesDocument ? root : null);
        work.Setup(x => x.ExecuteAsync(It.IsAny<Func<Task<ErrorOr<CommentReplyResponse>>>>(), It.IsAny<CancellationToken>()))
            .Returns((Func<Task<ErrorOr<CommentReplyResponse>>> operation, CancellationToken _) => operation());
        var service = new DocumentCommentService(current.Object, documents.Object, comments.Object, groups.Object,
            Mock.Of<IDocumentFileStorage>(), Mock.Of<IDocumentContentCodec>(), Mock.Of<INotificationRepository>(), work.Object, TimeProvider.System);
        // Act
        var result = await service.ReplyAsync(document.Id, root.Id,
            new CreateCommentReplyRequest(Guid.CreateVersion7(), "Ответ"));
        // Assert
        Assert.Equal(expected, result.FirstError.Code);
        comments.Verify(x => x.AddReply(It.IsAny<DocumentCommentReply>()), Times.Never);
    }
    [Fact]
    public async Task ResolveNotifiesOriginalCommentAuthor()
    {
        var owner = User.Create("https://issuer", "owner", "owner", "Владелец", null, false);
        var author = User.Create("https://issuer", "author", "author", "Проверяющий", null, false);
        var document = Document.CreateDraft("Диплом", owner.Id, null);
        var comment = DocumentComment.Create(document.Id, author.Id, new string('a', 64), Guid.CreateVersion7(),
            0, 4, new string('b', 64), "текст", "Исправьте", DateTime.UtcNow);
        var current = new Mock<ICurrentUserProvider>();
        var documents = new Mock<IDocumentRepository>();
        var comments = new Mock<IDocumentCommentRepository>();
        var notifications = new Mock<INotificationRepository>();
        var work = new Mock<IUnitOfWork>();
        Notification? createdNotification = null;
        current.Setup(x => x.GetAsync(It.IsAny<CancellationToken>())).ReturnsAsync((ErrorOr<User>)owner);
        documents.Setup(x => x.GetAsync(document.Id, false, It.IsAny<CancellationToken>())).ReturnsAsync(document);
        comments.Setup(x => x.GetAsync(document.Id, comment.Id, true, It.IsAny<CancellationToken>())).ReturnsAsync(comment);
        comments.Setup(x => x.GetAuthorNameAsync(author.Id, It.IsAny<CancellationToken>())).ReturnsAsync(author.DisplayName);
        notifications.Setup(x => x.GetNotificationAsync(author.Id, "DocumentCommentResolved", comment.Id,
            It.IsAny<CancellationToken>())).ReturnsAsync((Notification?)null);
        notifications.Setup(x => x.Add(It.IsAny<Notification>())).Callback<Notification>(x => createdNotification = x);
        work.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync((ErrorOr<Success>)Result.Success);
        var service = new DocumentCommentService(current.Object, documents.Object, comments.Object,
            Mock.Of<IGroupRepository>(), Mock.Of<IDocumentFileStorage>(), Mock.Of<IDocumentContentCodec>(),
            notifications.Object, work.Object, TimeProvider.System);

        var result = await service.ResolveAsync(document.Id, comment.Id);

        Assert.False(result.IsError);
        Assert.Equal(DocumentCommentStatus.Resolved, result.Value.Status);
        Assert.NotNull(createdNotification);
        Assert.Equal(author.Id, createdNotification.UserId);
        Assert.Equal(comment.Id, createdNotification.ReferenceId);
        Assert.Equal("DocumentCommentResolved", createdNotification.Type);
    }

    [Fact]
    public async Task AuthorCanDeleteOwnComment()
    {
        var author = User.Create("https://issuer", "author", "author", "Автор", null, false);
        var document = Document.CreateDraft("Диплом", author.Id, null);
        var comment = DocumentComment.Create(document.Id, author.Id, new string('a', 64), Guid.CreateVersion7(),
            0, 4, new string('b', 64), "текст", "Исправьте", DateTime.UtcNow);
        var current = new Mock<ICurrentUserProvider>();
        var documents = new Mock<IDocumentRepository>();
        var comments = new Mock<IDocumentCommentRepository>();
        var work = new Mock<IUnitOfWork>();
        current.Setup(x => x.GetAsync(It.IsAny<CancellationToken>())).ReturnsAsync((ErrorOr<User>)author);
        documents.Setup(x => x.GetAsync(document.Id, false, It.IsAny<CancellationToken>())).ReturnsAsync(document);
        comments.Setup(x => x.GetAsync(document.Id, comment.Id, true, It.IsAny<CancellationToken>())).ReturnsAsync(comment);
        work.Setup(x => x.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync((ErrorOr<Success>)Result.Success);
        var service = CreateService(current, documents, comments, work);

        var result = await service.DeleteAsync(document.Id, comment.Id);

        Assert.False(result.IsError);
        Assert.NotNull(comment.DeletedAtUtc);
        Assert.Equal(DocumentCommentStatus.Open, comment.Status);
        work.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task DocumentOwnerCannotDeleteAnotherUsersComment()
    {
        var owner = User.Create("https://issuer", "owner", "owner", "Владелец", null, false);
        var author = User.Create("https://issuer", "author", "author", "Автор", null, false);
        var document = Document.CreateDraft("Диплом", owner.Id, null);
        var comment = DocumentComment.Create(document.Id, author.Id, new string('a', 64), Guid.CreateVersion7(),
            0, 4, new string('b', 64), "текст", "Исправьте", DateTime.UtcNow);
        var current = new Mock<ICurrentUserProvider>();
        var documents = new Mock<IDocumentRepository>();
        var comments = new Mock<IDocumentCommentRepository>();
        var work = new Mock<IUnitOfWork>();
        current.Setup(x => x.GetAsync(It.IsAny<CancellationToken>())).ReturnsAsync((ErrorOr<User>)owner);
        documents.Setup(x => x.GetAsync(document.Id, false, It.IsAny<CancellationToken>())).ReturnsAsync(document);
        comments.Setup(x => x.GetAsync(document.Id, comment.Id, true, It.IsAny<CancellationToken>())).ReturnsAsync(comment);
        var service = CreateService(current, documents, comments, work);

        var result = await service.DeleteAsync(document.Id, comment.Id);

        Assert.Equal(DocumentCommentErrors.Forbidden, result.FirstError);
        Assert.Null(comment.DeletedAtUtc);
        work.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    private static DocumentCommentService CreateService(
        Mock<ICurrentUserProvider> current,
        Mock<IDocumentRepository> documents,
        Mock<IDocumentCommentRepository> comments,
        Mock<IUnitOfWork> work) => new(current.Object, documents.Object, comments.Object,
            Mock.Of<IGroupRepository>(), Mock.Of<IDocumentFileStorage>(), Mock.Of<IDocumentContentCodec>(),
            Mock.Of<INotificationRepository>(), work.Object, TimeProvider.System);
}
