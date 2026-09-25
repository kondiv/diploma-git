/*using DiplomaGit.Application.Styles;
using DiplomaGit.Domain.Styles;
using DiplomaGit.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace DiplomaGit.Infrastructure.Styles;

public sealed class StyleRepository(AppDbContext dbContext) : IStyleRepository
{
    public Task<Style?> GetByIdAsync(Guid id, CancellationToken ct) =>
        dbContext.Set<Style>().FirstOrDefaultAsync(s => s.Id == id, ct);

    public async Task<IReadOnlyCollection<Style>> GetAvailableForDocumentAsync(
        Guid documentId, Guid requestingUserId, CancellationToken ct)
    {
        // Зависит от того, как Document связан с Group в вашей модели.
        // Пример: личные стили пользователя + стили группы документа.
        var groupId = await dbContext.Set<Document>()
            .Where(d => d.Id == documentId)
            .Select(d => d.GroupId)
            .FirstOrDefaultAsync(ct);

        return await dbContext.Set<Style>()
            .Where(s => s.OwnerUserId == requestingUserId || (groupId != null && s.GroupId == groupId))
            .ToListAsync(ct);
    }

    public Task AddAsync(Style style, CancellationToken ct) =>
        dbContext.Set<Style>().AddAsync(style, ct).AsTask();

    public void Remove(Style style) => dbContext.Set<Style>().Remove(style);

    public Task SaveChangesAsync(CancellationToken ct) => dbContext.SaveChangesAsync(ct);
}*/