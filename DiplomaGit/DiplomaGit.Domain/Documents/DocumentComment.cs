using DiplomaGit.Domain.Common;

namespace DiplomaGit.Domain.Documents;

public sealed class DocumentComment : Entity
{
    public Guid DocumentId { get; private set; }
    public Guid AuthorUserId { get; private set; }
    public string CommitSha { get; private set; } = null!;
    public Guid BlockId { get; private set; }
    public int RangeStart { get; private set; }
    public int RangeEnd { get; private set; }
    public string SelectedTextHash { get; private set; } = null!;
    public string SelectedTextSnapshot { get; private set; } = null!;
    public string Text { get; private set; } = null!;
    public DocumentCommentStatus Status { get; private set; }
    public bool IsAnchorStale { get; private set; }
    public Guid? ResolvedByUserId { get; private set; }
    public DateTime? ResolvedAtUtc { get; private set; }
    public DateTime? DeletedAtUtc { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }
    public DateTime UpdatedAtUtc { get; private set; }

    private DocumentComment()
    {
    }

    private DocumentComment(Guid id)
        : base(id)
    {
    }

    public static DocumentComment Create(
        Guid documentId,
        Guid authorUserId,
        string commitSha,
        Guid blockId,
        int rangeStart,
        int rangeEnd,
        string selectedTextHash,
        string selectedTextSnapshot,
        string text,
        DateTime now)
    {
        if (documentId == Guid.Empty || authorUserId == Guid.Empty || blockId == Guid.Empty)
            throw new ArgumentException("Comment identifiers must not be empty.");
        
        if (commitSha.Length != 64 || selectedTextHash.Length != 64)
            throw new ArgumentException("Comment hashes must be SHA-256 values.");
        
        if (rangeStart < 0 || rangeEnd <= rangeStart)
            throw new ArgumentOutOfRangeException(nameof(rangeStart), "Comment range is invalid.");
        
        var normalizedText = text.Trim();
        
        if (normalizedText.Length is < 1 or > 4000)
            throw new ArgumentException("Comment text must contain from 1 to 4000 characters.", nameof(text));
        
        if (selectedTextSnapshot.Length is < 1 or > 300)
            throw new ArgumentException("Selected text snapshot must contain from 1 to 300 characters.");

        return new DocumentComment(Guid.CreateVersion7())
        {
            DocumentId = documentId,
            AuthorUserId = authorUserId,
            CommitSha = commitSha,
            BlockId = blockId,
            RangeStart = rangeStart,
            RangeEnd = rangeEnd,
            SelectedTextHash = selectedTextHash,
            SelectedTextSnapshot = selectedTextSnapshot,
            Text = normalizedText,
            Status = DocumentCommentStatus.Open,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };
    }

    public void Reanchor(int rangeStart, int rangeEnd, DateTime now)
    {
        if (rangeStart < 0 || rangeEnd <= rangeStart)
            throw new ArgumentOutOfRangeException(nameof(rangeStart));
        
        RangeStart = rangeStart;
        RangeEnd = rangeEnd;
        IsAnchorStale = false;
        UpdatedAtUtc = now;
    }

    public void MarkAnchorStale(DateTime now)
    {
        if (IsAnchorStale)
            return;

        IsAnchorStale = true;
        UpdatedAtUtc = now;
    }

    public bool Resolve(Guid userId, DateTime now)
    {
        if (Status == DocumentCommentStatus.Resolved)
            return false;

        Status = DocumentCommentStatus.Resolved;
        ResolvedByUserId = userId;
        ResolvedAtUtc = now;
        UpdatedAtUtc = now;
        
        return true;
    }

    public bool Reopen(DateTime now)
    {
        if (Status == DocumentCommentStatus.Open)
            return false;

        Status = DocumentCommentStatus.Open;
        ResolvedByUserId = null;
        ResolvedAtUtc = null;
        UpdatedAtUtc = now;
        
        return true;
    }

    public bool Delete(Guid userId, DateTime now)
    {
        if (DeletedAtUtc is not null)
            return false;

        DeletedAtUtc = now;
        Status = DocumentCommentStatus.Resolved;
        ResolvedByUserId = userId;
        ResolvedAtUtc = now;
        UpdatedAtUtc = now;
        
        return true;
    }
}
