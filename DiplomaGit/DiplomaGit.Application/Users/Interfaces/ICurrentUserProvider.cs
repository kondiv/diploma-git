using DiplomaGit.Domain.Users;
using ErrorOr;

namespace DiplomaGit.Application.Users.Interfaces;

public interface ICurrentUserProvider
{
    Task<ErrorOr<User>> GetAsync(CancellationToken cancellationToken = default);
}
