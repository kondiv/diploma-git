using ErrorOr;

namespace DiplomaGit.Application.Common.Interfaces;

public interface IUnitOfWork
{
    Task<ErrorOr<Success>> SaveChangesAsync(CancellationToken cancellationToken = default);

    void ClearTrackedChanges();
}
