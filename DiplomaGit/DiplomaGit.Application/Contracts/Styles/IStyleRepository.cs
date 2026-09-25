using DiplomaGit.Domain.Styles;

namespace DiplomaGit.Application.Styles;

public interface IStyleRepository
{
    Task<Style?> GetByIdAsync(Guid id, CancellationToken ct);

    /// <summary>
    /// Возвращает стили, доступные в контексте документа:
    /// личные стили пользователя + стили группы, к которой относится документ.
    /// </summary>
    Task<IReadOnlyCollection<Style>> GetAvailableForDocumentAsync(
        Guid documentId, Guid requestingUserId, CancellationToken ct);

    Task AddAsync(Style style, CancellationToken ct);
    void Remove(Style style);
    Task SaveChangesAsync(CancellationToken ct);
}

/// <summary>
/// Разрешает контекст доступа к документу: имеет ли пользователь доступ,
/// и к какой группе привязан документ (если привязан).
/// </summary>
public interface IDocumentAccessContextProvider
{
    Task<DocumentAccessContext> GetAsync(Guid documentId, Guid requestingUserId, CancellationToken ct);
}

public sealed record DocumentAccessContext(Guid DocumentId, Guid? GroupId, bool HasAccess);