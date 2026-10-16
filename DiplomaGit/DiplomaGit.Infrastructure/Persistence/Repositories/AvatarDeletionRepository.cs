using DiplomaGit.Application.Users.Interfaces;
using DiplomaGit.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace DiplomaGit.Infrastructure.Persistence.Repositories;

public sealed class AvatarDeletionRepository(AppDbContext dbContext) : IAvatarDeletionRepository
{
    public void Add(PendingAvatarDeletion deletion) => dbContext.PendingAvatarDeletions.Add(deletion);

    public async Task<IReadOnlyCollection<PendingAvatarDeletion>> ListPendingAsync(
        int limit, CancellationToken cancellationToken = default) =>
        await dbContext.PendingAvatarDeletions.OrderBy(value => value.CreatedAtUtc)
            .ThenBy(value => value.Id).Take(limit).ToArrayAsync(cancellationToken);

    public void Remove(PendingAvatarDeletion deletion) => dbContext.PendingAvatarDeletions.Remove(deletion);
}
