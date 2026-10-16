using DiplomaGit.Application.Users.Interfaces;
using DiplomaGit.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace DiplomaGit.Infrastructure.Persistence.Repositories;

public sealed class UserRepository(AppDbContext dbContext) : IUserRepository
{
    public async Task<IReadOnlyCollection<User>> FindVerifiedUsersAsync(
        string normalizedEmail,
        CancellationToken cancellationToken = default) =>
        await dbContext.Users
            .Where(user => user.NormalizedEmail == normalizedEmail && user.EmailVerified)
            .Take(2)
            .ToArrayAsync(cancellationToken);

    public Task<User?> GetByIdentityAsync(
        string identityIssuer,
        string identitySubject,
        bool trackChanges,
        CancellationToken cancellationToken = default)
    {
        var query = trackChanges
            ? dbContext.Users.AsQueryable()
            : dbContext.Users.AsNoTracking();

        return query.SingleOrDefaultAsync(
            user => user.IdentityIssuer == identityIssuer
                && user.IdentitySubject == identitySubject,
            cancellationToken);
    }

    public Task<User?> GetByIdAsync(
        Guid userId,
        bool trackChanges,
        CancellationToken cancellationToken = default)
    {
        var query = trackChanges
            ? dbContext.Users.AsQueryable()
            : dbContext.Users.AsNoTracking();

        return query.SingleOrDefaultAsync(user => user.Id == userId, cancellationToken);
    }

    public void Add(User user) => dbContext.Users.Add(user);
}
