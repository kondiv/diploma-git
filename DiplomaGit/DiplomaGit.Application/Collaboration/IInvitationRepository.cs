using DiplomaGit.Domain.Groups;
using DiplomaGit.Domain.Users;

namespace DiplomaGit.Application.Collaboration;

public interface IInvitationRepository
{
    Task<GroupInvitation?> GetInvitationAsync(Guid invitationId, CancellationToken cancellationToken);

    Task<GroupInvitation?> GetPendingAsync(Guid groupId, string email, CancellationToken cancellationToken);

    Task<IReadOnlyCollection<GroupInvitation>> ListGroupAsync(Guid groupId, int page, int pageSize, CancellationToken cancellationToken);

    Task<IReadOnlyCollection<GroupInvitation>> ListIncomingAsync(User user, CancellationToken cancellationToken);

    Task<IReadOnlyCollection<GroupInvitation>> ListExpiredAsync(DateTime utcNow, int batchSize, CancellationToken cancellationToken);

    void Add(GroupInvitation invitation);

    void Remove(GroupInvitation invitation);
}
