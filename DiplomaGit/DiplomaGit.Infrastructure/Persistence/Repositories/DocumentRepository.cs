using DiplomaGit.Application.Documents;
using DiplomaGit.Application.Contracts.Documents.Responses;
using DiplomaGit.Domain.Documents;
using DiplomaGit.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DiplomaGit.Infrastructure.Persistence.Repositories;

public sealed class DocumentRepository(AppDbContext dbContext) : IDocumentRepository
{
    public async Task<bool> IsStyleInUseAsync(Guid styleId, CancellationToken cancellationToken = default) =>
        await dbContext.Documents.AnyAsync(document => document.StyleId == styleId, cancellationToken)
        || await dbContext.DocumentTemplates.AnyAsync(template => template.StyleId == styleId, cancellationToken);

    public void RemoveStyle(DocumentStyle style) => dbContext.DocumentStyles.Remove(style);
    public Task<Document?> GetAsync(
        Guid documentId,
        bool trackChanges,
        CancellationToken cancellationToken = default)
    {
        var query = trackChanges
            ? dbContext.Documents.AsQueryable()
            : dbContext.Documents.AsNoTracking();

        return query.SingleOrDefaultAsync(
            document => document.Id == documentId,
            cancellationToken);
    }

    public async Task<IReadOnlyCollection<Document>> ListCreatedByUserAsync(
        Guid userId,
        CancellationToken cancellationToken = default) =>
        await dbContext.Documents
            .AsNoTracking()
            .Where(document => document.CreatedByUserId == userId)
            .OrderByDescending(document => document.UpdatedAtUtc)
            .ThenBy(document => document.Id)
            .ToArrayAsync(cancellationToken);

    public async Task<IReadOnlyCollection<Document>> ListByGroupAsync(
        Guid groupId,
        CancellationToken cancellationToken = default) =>
        await dbContext.Documents
            .AsNoTracking()
            .Where(document => document.GroupId == groupId)
            .OrderByDescending(document => document.UpdatedAtUtc)
            .ThenBy(document => document.Id)
            .ToArrayAsync(cancellationToken);

    public Task<bool> StyleExistsAsync(
        Guid styleId,
        CancellationToken cancellationToken = default) =>
        dbContext.DocumentStyles
            .AsNoTracking()
            .AnyAsync(style => style.Id == styleId, cancellationToken);

    public Task<DocumentStyle?> GetStyleAsync(
        Guid styleId,
        bool trackChanges,
        CancellationToken cancellationToken = default)
    {
        var query = trackChanges
            ? dbContext.DocumentStyles.AsQueryable()
            : dbContext.DocumentStyles.AsNoTracking();

        return query.SingleOrDefaultAsync(style => style.Id == styleId, cancellationToken);
    }

    public async Task<IReadOnlyCollection<DocumentStyle>> ListAvailableStylesAsync(
        Guid userId,
        Guid? groupId,
        CancellationToken cancellationToken = default) =>
        await dbContext.DocumentStyles
            .AsNoTracking()
            .Where(style =>
                style.CreatedByUserId == null && style.GroupId == null
                || groupId == null && style.CreatedByUserId == userId && style.GroupId == null
                || groupId != null && style.GroupId == groupId)
            .OrderByDescending(style => style.CreatedByUserId == null && style.GroupId == null)
            .ThenBy(style => style.Name)
            .ThenBy(style => style.Id)
            .ToArrayAsync(cancellationToken);

    public Task<bool> HasUserAccessAsync(
        Guid documentId,
        Guid userId,
        DocumentAccessLevel? permission,
        CancellationToken cancellationToken = default)
    {
        var query = dbContext.DocumentUserAccesses
            .AsNoTracking()
            .Where(access => access.DocumentId == documentId && access.UserId == userId);

        query = permission switch
        {
            DocumentAccessLevel.View => query.Where(access => access.CanView),
            DocumentAccessLevel.Comment => query.Where(access => access.CanComment),
            DocumentAccessLevel.Edit => query.Where(access => access.CanEdit),
            DocumentAccessLevel.ManageGit => query.Where(access => access.CanManageGit),
            null => query.Where(access => access.CanView),
            _ => query.Where(_ => false)
        };

        return query.AnyAsync(cancellationToken);
    }

    public Task<DocumentUserAccess?> GetUserAccessAsync(
        Guid documentId,
        Guid userId,
        bool trackChanges,
        CancellationToken cancellationToken = default)
    {
        var query = trackChanges
            ? dbContext.DocumentUserAccesses.AsQueryable()
            : dbContext.DocumentUserAccesses.AsNoTracking();

        return query.SingleOrDefaultAsync(
            access => access.DocumentId == documentId && access.UserId == userId,
            cancellationToken);
    }

    public async Task<IReadOnlyCollection<DocumentUserAccessResponse>> ListDocumentUsersAsync(
        Guid documentId,
        Guid ownerUserId,
        CancellationToken cancellationToken = default)
    {
        var owner = await dbContext.Users
            .AsNoTracking()
            .Where(user => user.Id == ownerUserId)
            .Select(user => new DocumentUserAccessResponse
            {
                UserId = user.Id,
                Name = user.DisplayName,
                IsOwner = true,
                CanView = true,
                CanComment = true,
                CanEdit = true,
                CanManageGit = true
            })
            .SingleAsync(cancellationToken);

        var users = await dbContext.DocumentUserAccesses
            .AsNoTracking()
            .Where(access => access.DocumentId == documentId)
            .Join(
                dbContext.Users.AsNoTracking(),
                access => access.UserId,
                user => user.Id,
                (access, user) => new DocumentUserAccessResponse
                {
                    UserId = user.Id,
                    Name = user.DisplayName,
                    IsOwner = false,
                    CanView = access.CanView,
                    CanComment = access.CanComment,
                    CanEdit = access.CanEdit,
                    CanManageGit = access.CanManageGit
                })
            .OrderBy(user => user.Name)
            .ThenBy(user => user.UserId)
            .ToArrayAsync(cancellationToken);

        return [owner, .. users];
    }

    public Task<DocumentShareLink?> GetShareLinkByTokenHashAsync(
        string tokenHash,
        bool trackChanges,
        CancellationToken cancellationToken = default)
    {
        var query = trackChanges
            ? dbContext.DocumentShareLinks.AsQueryable()
            : dbContext.DocumentShareLinks.AsNoTracking();

        return query.SingleOrDefaultAsync(
            shareLink => shareLink.TokenHash == tokenHash,
            cancellationToken);
    }

    public void Add(Document document) => dbContext.Documents.Add(document);

    public void AddStyle(DocumentStyle style) => dbContext.DocumentStyles.Add(style);

    public void AddUserAccess(DocumentUserAccess userAccess) =>
        dbContext.DocumentUserAccesses.Add(userAccess);

    public void AddShareLink(DocumentShareLink shareLink) =>
        dbContext.DocumentShareLinks.Add(shareLink);

    public void Remove(Document document) => dbContext.Documents.Remove(document);
}
