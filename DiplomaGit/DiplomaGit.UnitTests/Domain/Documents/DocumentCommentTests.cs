using DiplomaGit.Domain.Documents;
using Xunit;

namespace DiplomaGit.UnitTests.Domain.Documents;

public sealed class DocumentCommentTests
{
    [Theory]
    [InlineData(301)]
    [InlineData(10000)]
    public void LongSelectionSnapshotIsPreserved(int length)
    {
        // Arrange
        var snapshot = new string('я', length);
        // Act
        var comment = DocumentComment.Create(Guid.CreateVersion7(), Guid.CreateVersion7(), new string('a', 64),
            Guid.CreateVersion7(), 0, length, new string('b', 64), snapshot, "Комментарий", DateTime.UtcNow);

        // Assert
        Assert.Equal(snapshot, comment.SelectedTextSnapshot);
        Assert.Equal(length, comment.RangeEnd);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(10001)]
    public void SelectionSnapshotOutsideLimitsIsRejected(int length)
    {
        // Arrange
        var snapshot = new string('я', length);
        // Act
        var error = Record.Exception(() => DocumentComment.Create(Guid.CreateVersion7(), Guid.CreateVersion7(),
            new string('a', 64), Guid.CreateVersion7(), 0, Math.Max(1, length), new string('b', 64),
            snapshot, "Комментарий", DateTime.UtcNow));
        // Assert
        Assert.IsType<ArgumentException>(error);
    }

    [Fact]
    public void ResolveAndReopenKeepAnchorAndAuthor()
    {
        var authorId = Guid.CreateVersion7();
        var blockId = Guid.CreateVersion7();
        var now = DateTime.UtcNow;
        var comment = DocumentComment.Create(Guid.CreateVersion7(), authorId, new string('a', 64), blockId,
            2, 7, new string('b', 64), "текст", "Исправьте", now);

        Assert.True(comment.Resolve(Guid.CreateVersion7(), now.AddMinutes(1)));
        Assert.Equal(DocumentCommentStatus.Resolved, comment.Status);
        Assert.True(comment.Reopen(now.AddMinutes(2)));
        Assert.Equal(DocumentCommentStatus.Open, comment.Status);
        Assert.Equal(authorId, comment.AuthorUserId);
        Assert.Equal(blockId, comment.BlockId);
        Assert.Null(comment.ResolvedByUserId);
    }

    [Fact]
    public void MissingAnchorCanBecomeStaleWithoutClosingComment()
    {
        var comment = DocumentComment.Create(Guid.CreateVersion7(), Guid.CreateVersion7(), new string('a', 64),
            Guid.CreateVersion7(), 0, 4, new string('b', 64), "тест", "Комментарий", DateTime.UtcNow);

        comment.MarkAnchorStale(DateTime.UtcNow.AddMinutes(1));

        Assert.True(comment.IsAnchorStale);
        Assert.Equal(DocumentCommentStatus.Open, comment.Status);
    }

    [Fact]
    public void DeleteKeepsRecordAndDiscussionOpen()
    {
        var authorId = Guid.CreateVersion7();
        var now = DateTime.UtcNow;
        var comment = DocumentComment.Create(Guid.CreateVersion7(), authorId, new string('a', 64),
            Guid.CreateVersion7(), 0, 4, new string('b', 64), "тест", "Комментарий", now);

        var changed = comment.Delete(authorId, now.AddMinutes(1));

        Assert.True(changed);
        Assert.Equal(now.AddMinutes(1), comment.DeletedAtUtc);
        Assert.Equal(DocumentCommentStatus.Open, comment.Status);
        Assert.Null(comment.ResolvedByUserId);
        Assert.False(comment.Delete(authorId, now.AddMinutes(2)));
    }
}
