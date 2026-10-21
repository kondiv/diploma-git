using DiplomaGit.Application.Documents;
using DiplomaGit.Domain.Documents;
using Microsoft.EntityFrameworkCore;

namespace DiplomaGit.Infrastructure.Persistence.Repositories;

public sealed class DocumentTemplateRepository(AppDbContext db) : IDocumentTemplateRepository
{
    public Task<DocumentTemplate?> GetAsync(Guid id, bool trackChanges, CancellationToken cancellationToken = default) =>
        (trackChanges ? db.DocumentTemplates.AsQueryable() : db.DocumentTemplates.AsNoTracking())
        .SingleOrDefaultAsync(template => template.Id == id, cancellationToken);

    public async Task<IReadOnlyCollection<DocumentTemplate>> ListAvailableAsync(Guid userId, Guid? groupId, CancellationToken cancellationToken = default) =>
        await db.DocumentTemplates.AsNoTracking()
            .Where(template => template.CreatedByUserId == null && template.GroupId == null
                || groupId == null && template.GroupId == null && template.CreatedByUserId == userId
                || groupId != null && template.GroupId == groupId)
            .OrderBy(template => template.Name).ThenBy(template => template.Id).ToArrayAsync(cancellationToken);

    public void Add(DocumentTemplate documentTemplate) => db.DocumentTemplates.Add(documentTemplate);
}
