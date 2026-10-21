using DiplomaGit.Domain.Documents;

namespace DiplomaGit.Application.Documents;

public interface IDocumentTemplateRepository
{
    Task<DocumentTemplate?> GetAsync(Guid id, bool trackChanges, CancellationToken cancellationToken = default);
    Task<IReadOnlyCollection<DocumentTemplate>> ListAvailableAsync(Guid userId, Guid? groupId, CancellationToken cancellationToken = default);
    void Add(DocumentTemplate documentTemplate);
}
