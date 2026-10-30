using DiplomaGit.Application.Contracts.Documents.Responses;
using DiplomaGit.Application.Documents;
using DiplomaGit.Domain.Documents;
using Microsoft.EntityFrameworkCore;

namespace DiplomaGit.Infrastructure.Persistence.Repositories;

public sealed class DocumentCommentRepository(AppDbContext dbContext) : IDocumentCommentRepository
{
    public Task<DocumentComment?> GetAsync(
        Guid documentId,
        Guid commentId,
        bool trackChanges,
        CancellationToken cancellationToken)
    {
        var query = trackChanges
            ? dbContext.DocumentComments.AsQueryable()
            : dbContext.DocumentComments.AsNoTracking();

        return query.SingleOrDefaultAsync(
            comment => comment.DocumentId == documentId && comment.Id == commentId,
            cancellationToken);
    }

    public async Task<IReadOnlyCollection<DocumentComment>> ListTrackedAsync(
        Guid documentId,
        CancellationToken cancellationToken) =>
        await dbContext.DocumentComments
            .Where(comment => comment.DocumentId == documentId)
            .ToArrayAsync(cancellationToken);

    public async Task<IReadOnlyCollection<DocumentCommentResponse>> ListResponsesAsync(
        Guid documentId,
        CancellationToken cancellationToken) =>
        await (from comment in dbContext.DocumentComments.AsNoTracking()
               join author in dbContext.Users.AsNoTracking() on comment.AuthorUserId equals author.Id
               where comment.DocumentId == documentId
               orderby comment.CreatedAtUtc, comment.Id
               select new DocumentCommentResponse
               {
                   Id = comment.Id,
                   DocumentId = comment.DocumentId,
                   AuthorUserId = comment.AuthorUserId,
                   AuthorName = author.DisplayName,
                   CommitSha = comment.CommitSha,
                   BlockId = comment.BlockId,
                   RangeStart = comment.RangeStart,
                   RangeEnd = comment.RangeEnd,
                   SelectedTextHash = comment.SelectedTextHash,
                   SelectedTextSnapshot = comment.SelectedTextSnapshot,
                   Text = comment.DeletedAtUtc == null ? comment.Text : string.Empty,
                   Status = comment.Status,
                   IsAnchorStale = comment.IsAnchorStale,
                   ResolvedByUserId = comment.ResolvedByUserId,
                   ResolvedAtUtc = comment.ResolvedAtUtc,
                   IsDeleted = comment.DeletedAtUtc != null,
                   DeletedAtUtc = comment.DeletedAtUtc,
                   CreatedAtUtc = comment.CreatedAtUtc,
                   UpdatedAtUtc = comment.UpdatedAtUtc
               }).ToArrayAsync(cancellationToken);

    public Task<string?> GetAuthorNameAsync(
        Guid authorUserId,
        CancellationToken cancellationToken) =>
        dbContext.Users
            .AsNoTracking()
            .Where(user => user.Id == authorUserId)
            .Select(user => user.DisplayName)
            .SingleOrDefaultAsync(cancellationToken);

    public void Add(DocumentComment comment) =>
        dbContext.DocumentComments.Add(comment);
}
