using DiplomaGit.Domain.Common;

namespace DiplomaGit.Domain.Documents;

public sealed class DocumentCommentReply : Entity
{
    public Guid DocumentId { get; private set; }
    public Guid CommentId { get; private set; }
    public Guid AuthorUserId { get; private set; }
    public Guid RequestId { get; private set; }
    public string Text { get; private set; } = null!;
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }
    public DateTime? DeletedAtUtc { get; private set; }

    private DocumentCommentReply() { }
    private DocumentCommentReply(Guid id) : base(id) { }

    public static DocumentCommentReply Create(Guid documentId, Guid commentId, Guid authorId, Guid requestId, string text, DateTime now)
    {
        if (documentId == Guid.Empty || commentId == Guid.Empty || authorId == Guid.Empty || requestId == Guid.Empty)
            throw new ArgumentException("Reply identifiers must not be empty.");
        var normalized = text.Trim();
        if (normalized.Length is < 1 or > 4000)
            throw new ArgumentException("Reply text must contain from 1 to 4000 characters.", nameof(text));
        return new DocumentCommentReply(Guid.CreateVersion7())
        {
            DocumentId = documentId, CommentId = commentId, AuthorUserId = authorId,
            RequestId = requestId, Text = normalized, CreatedAtUtc = now, UpdatedAtUtc = now
        };
    }
}
