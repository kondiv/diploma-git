using DiplomaGit.Domain.Documents;
using Xunit;

namespace DiplomaGit.UnitTests.Domain.Documents;

public sealed class DocumentCommentTests
{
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
    public void DeleteKeepsRecordButResolvesDiscussion()
    {
        var authorId = Guid.CreateVersion7();
        var now = DateTime.UtcNow;
        var comment = DocumentComment.Create(Guid.CreateVersion7(), authorId, new string('a', 64),
            Guid.CreateVersion7(), 0, 4, new string('b', 64), "тест", "Комментарий", now);

        var changed = comment.Delete(authorId, now.AddMinutes(1));

        Assert.True(changed);
        Assert.Equal(now.AddMinutes(1), comment.DeletedAtUtc);
        Assert.Equal(DocumentCommentStatus.Resolved, comment.Status);
        Assert.Equal(authorId, comment.ResolvedByUserId);
        Assert.False(comment.Delete(authorId, now.AddMinutes(2)));
    }
}
