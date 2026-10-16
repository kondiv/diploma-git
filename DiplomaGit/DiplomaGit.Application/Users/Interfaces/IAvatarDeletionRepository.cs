using DiplomaGit.Domain.Users;

namespace DiplomaGit.Application.Users.Interfaces;

public interface IAvatarDeletionRepository
{
    void Add(PendingAvatarDeletion deletion);
    Task<IReadOnlyCollection<PendingAvatarDeletion>> ListPendingAsync(
        int limit, CancellationToken cancellationToken = default);
    void Remove(PendingAvatarDeletion deletion);
}
