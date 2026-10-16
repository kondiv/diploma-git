using ErrorOr;

namespace DiplomaGit.Application.Common.Interfaces;

public interface IUnitOfWork
{
    Task<ErrorOr<Success>> SaveChangesAsync(CancellationToken cancellationToken = default);

    Task<ErrorOr<T>> ExecuteAsync<T>(
        Func<Task<ErrorOr<T>>> operation,
        CancellationToken cancellationToken = default);

    void ClearTrackedChanges();
}
