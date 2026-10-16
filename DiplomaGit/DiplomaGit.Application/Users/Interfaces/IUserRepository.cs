using DiplomaGit.Domain.Users;

namespace DiplomaGit.Application.Users.Interfaces;

public interface IUserRepository
{
    Task<IReadOnlyCollection<User>> FindVerifiedUsersAsync(
        string normalizedEmail,
        CancellationToken cancellationToken = default);

    Task<User?> GetByIdentityAsync(
        string identityIssuer,
        string identitySubject,
        bool trackChanges,
        CancellationToken cancellationToken = default);

    Task<User?> GetByIdAsync(
        Guid userId,
        bool trackChanges,
        CancellationToken cancellationToken = default);

    void Add(User user);
}
