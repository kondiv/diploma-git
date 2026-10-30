using DiplomaGit.Application.Collaboration;
using DiplomaGit.Application.Common.Interfaces;
using DiplomaGit.Application.Documents;
using DiplomaGit.Application.Groups;
using DiplomaGit.Application.Users.Interfaces;
using DiplomaGit.Domain.Documents;
using DiplomaGit.Domain.Notifications;
using DiplomaGit.Domain.Users;
using ErrorOr;
using Moq;
using Xunit;

namespace DiplomaGit.UnitTests.Application.Documents;

public sealed class DocumentCommentServiceTests
{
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
        Assert.Equal(DocumentCommentStatus.Resolved, comment.Status);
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
