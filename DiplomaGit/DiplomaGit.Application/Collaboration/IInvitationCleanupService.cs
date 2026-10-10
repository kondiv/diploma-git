using ErrorOr;

namespace DiplomaGit.Application.Collaboration;

public interface IInvitationCleanupService
{
    Task<ErrorOr<int>> DeleteExpiredAsync(CancellationToken cancellationToken = default);
}
