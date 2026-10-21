using DiplomaGit.Domain.Documents;
using DiplomaGit.Application.Contracts.Documents.Responses;

namespace DiplomaGit.Application.Documents;

public interface IDocumentRepository
{
    Task<Document?> GetAsync(
        Guid documentId,
        bool trackChanges,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyCollection<Document>> ListCreatedByUserAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyCollection<Document>> ListByGroupAsync(
        Guid groupId,
        CancellationToken cancellationToken = default);

    Task<bool> StyleExistsAsync(
        Guid styleId,
        CancellationToken cancellationToken = default);

    Task<DocumentStyle?> GetStyleAsync(
        Guid styleId,
        bool trackChanges,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyCollection<DocumentStyle>> ListAvailableStylesAsync(
        Guid userId,
        Guid? groupId,
        CancellationToken cancellationToken = default);

    Task<bool> HasUserAccessAsync(
        Guid documentId,
        Guid userId,
        DocumentAccessLevel? permission,
        CancellationToken cancellationToken = default);

    Task<DocumentUserAccess?> GetUserAccessAsync(
        Guid documentId,
        Guid userId,
        bool trackChanges,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyCollection<DocumentUserAccessResponse>> ListDocumentUsersAsync(
        Guid documentId,
        Guid ownerUserId,
        CancellationToken cancellationToken = default);

    Task<DocumentShareLink?> GetShareLinkByTokenHashAsync(
        string tokenHash,
        bool trackChanges,
        CancellationToken cancellationToken = default);

    void Add(Document document);

    void AddStyle(DocumentStyle style);
    Task<bool> IsStyleInUseAsync(Guid styleId, CancellationToken cancellationToken = default);
    void RemoveStyle(DocumentStyle style);

    void AddUserAccess(DocumentUserAccess userAccess);

    void AddShareLink(DocumentShareLink shareLink);

    void Remove(Document document);
}
