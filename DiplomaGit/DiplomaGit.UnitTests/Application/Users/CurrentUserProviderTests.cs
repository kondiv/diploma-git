using DiplomaGit.Application.Common.Errors;
using DiplomaGit.Application.Common.Interfaces;
using DiplomaGit.Application.Users.Interfaces;
using DiplomaGit.Application.Users.Models;
using DiplomaGit.Application.Users.Services;
using DiplomaGit.Domain.Users;
using ErrorOr;
using Xunit;

namespace DiplomaGit.UnitTests.Application.Users;

public sealed class CurrentUserProviderTests
{
    [Fact]
    public async Task GetAsyncCreatesLocalUserWhenIdentityIsNew()
    {
        var repository = new FakeUserRepository();
        var unitOfWork = new FakeUnitOfWork();
        var sut = new CurrentUserProvider(
            new FakeIdentityProvider(CreateIdentity()),
            repository,
            unitOfWork);

        var result = await sut.GetAsync();

        Assert.False(result.IsError);
        Assert.Same(repository.AddedUser, result.Value);
        Assert.Equal("subject-1", result.Value.IdentitySubject);
        Assert.Equal("username", result.Value.DisplayName);
        Assert.Equal(1, unitOfWork.SaveCalls);
    }

    [Fact]
    public async Task GetAsyncSynchronizesIdentityProjectionWhenUserExists()
    {
        var existingUser = User.Create(
            "https://issuer.example/realm",
            "subject-1",
            "old-name",
            "Custom Display Name",
            "old@example.com",
            emailVerified: false);
        var repository = new FakeUserRepository { ExistingUser = existingUser };
        var unitOfWork = new FakeUnitOfWork();
        var sut = new CurrentUserProvider(
            new FakeIdentityProvider(CreateIdentity()),
            repository,
            unitOfWork);

        var result = await sut.GetAsync();

        Assert.False(result.IsError);
        Assert.Equal("username", existingUser.Username);
        Assert.Equal("Custom Display Name", existingUser.DisplayName);
        Assert.Equal("user@example.com", existingUser.Email);
        Assert.True(existingUser.EmailVerified);
        Assert.Equal(1, unitOfWork.SaveCalls);
    }

    [Fact]
    public async Task GetAsyncLoadsCreatedUserWhenConcurrentInsertWins()
    {
        var winner = User.Create(
            "https://issuer.example/realm",
            "subject-1",
            "username",
            "username",
            "user@example.com",
            emailVerified: true);
        var repository = new FakeUserRepository { UserAfterClear = winner };
        var unitOfWork = new FakeUnitOfWork(PersistenceErrors.UserProfileAlreadyExists);
        var sut = new CurrentUserProvider(
            new FakeIdentityProvider(CreateIdentity()),
            repository,
            unitOfWork);

        var result = await sut.GetAsync();

        Assert.False(result.IsError);
        Assert.Same(winner, result.Value);
        Assert.Equal(1, unitOfWork.ClearCalls);
    }

    private static ExternalIdentity CreateIdentity() => new(
        "https://issuer.example/realm",
        "subject-1",
        "username",
        "user@example.com",
        EmailVerified: true);

    private sealed class FakeIdentityProvider(ExternalIdentity identity) : ICurrentIdentityProvider
    {
        public ErrorOr<ExternalIdentity> GetCurrent() => identity;
    }

    private sealed class FakeUserRepository : IUserRepository
    {
        private int _identityQueries;

        public User? ExistingUser { get; init; }

        public User? UserAfterClear { get; init; }

        public User? AddedUser { get; private set; }

        public Task<User?> GetByIdentityAsync(
            string identityIssuer,
            string identitySubject,
            bool trackChanges,
            CancellationToken cancellationToken = default)
        {
            _identityQueries++;
            return Task.FromResult(_identityQueries == 1 ? ExistingUser : UserAfterClear);
        }

        public Task<User?> GetByIdAsync(
            Guid userId,
            bool trackChanges,
            CancellationToken cancellationToken = default) => Task.FromResult<User?>(null);

        public void Add(User user) => AddedUser = user;
    }

    private sealed class FakeUnitOfWork(params Error[] errors) : IUnitOfWork
    {
        public int SaveCalls { get; private set; }

        public int ClearCalls { get; private set; }

        public Task<ErrorOr<Success>> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveCalls++;
            ErrorOr<Success> result = errors.Length == 0 ? Result.Success : errors.ToList();
            return Task.FromResult(result);
        }

        public void ClearTrackedChanges() => ClearCalls++;
    }
}
