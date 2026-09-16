using DiplomaGit.Application.Common.Errors;
using DiplomaGit.Application.Common.Interfaces;
using DiplomaGit.Application.Users.Interfaces;
using DiplomaGit.Application.Users.Models;
using DiplomaGit.Application.Users.Services;
using DiplomaGit.Domain.Users;
using ErrorOr;
using Xunit;

namespace DiplomaGit.UnitTests.Application.Users;

public sealed class UserServiceTests
{
    [Fact]
    public async Task UploadAvatarRejectsContentWhoseSignatureDoesNotMatchMimeType()
    {
        var sut = CreateService(out _, out _);

        var result = await sut.UploadAvatarAsync([0x00, 0x01, 0x02], "image/png");

        Assert.True(result.IsError);
        Assert.Equal("User.UnsupportedAvatarFormat", result.FirstError.Code);
    }

    [Fact]
    public async Task UploadAvatarDeletesNewObjectWhenDatabaseSaveFails()
    {
        var sut = CreateService(
            out var storage,
            out _,
            PersistenceErrors.ConcurrencyConflict);

        var result = await sut.UploadAvatarAsync(
            [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A],
            "image/png");

        Assert.True(result.IsError);
        Assert.Single(storage.UploadedKeys);
        Assert.Equal(storage.UploadedKeys, storage.DeletedKeys);
    }

    [Fact]
    public async Task DeleteAvatarWithoutExistingObjectIsIdempotent()
    {
        var sut = CreateService(out var storage, out var unitOfWork);

        var result = await sut.DeleteAvatarAsync();

        Assert.False(result.IsError);
        Assert.Empty(storage.DeletedKeys);
        Assert.Equal(0, unitOfWork.SaveCalls);
    }

    private static UserService CreateService(
        out FakeAvatarStorage storage,
        out FakeUnitOfWork unitOfWork,
        params Error[] saveErrors)
    {
        var user = User.Create(
            "https://issuer.example/realm",
            "subject-1",
            "username",
            "Display Name",
            "user@example.com",
            emailVerified: true);
        storage = new FakeAvatarStorage();
        unitOfWork = new FakeUnitOfWork(saveErrors);

        return new UserService(
            new FakeCurrentUserProvider(user),
            new EmptyUserRepository(),
            storage,
            unitOfWork);
    }

    private sealed class FakeCurrentUserProvider(User user) : ICurrentUserProvider
    {
        public Task<ErrorOr<User>> GetAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<ErrorOr<User>>(user);
    }

    private sealed class EmptyUserRepository : IUserRepository
    {
        public Task<User?> GetByIdentityAsync(
            string identityIssuer,
            string identitySubject,
            bool trackChanges,
            CancellationToken cancellationToken = default) => Task.FromResult<User?>(null);

        public Task<User?> GetByIdAsync(
            Guid userId,
            bool trackChanges,
            CancellationToken cancellationToken = default) => Task.FromResult<User?>(null);

        public void Add(User user)
        {
        }
    }

    private sealed class FakeAvatarStorage : IAvatarStorage
    {
        public List<string> UploadedKeys { get; } = [];

        public List<string> DeletedKeys { get; } = [];

        public Task<ErrorOr<Success>> UploadAsync(
            string key,
            byte[] content,
            string contentType,
            CancellationToken cancellationToken = default)
        {
            UploadedKeys.Add(key);
            return Task.FromResult<ErrorOr<Success>>(Result.Success);
        }

        public Task<ErrorOr<AvatarFile>> DownloadAsync(
            string key,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<ErrorOr<AvatarFile>>(new AvatarFile([], "image/png", string.Empty));

        public Task<ErrorOr<Success>> DeleteAsync(
            string key,
            CancellationToken cancellationToken = default)
        {
            DeletedKeys.Add(key);
            return Task.FromResult<ErrorOr<Success>>(Result.Success);
        }
    }

    private sealed class FakeUnitOfWork(params Error[] errors) : IUnitOfWork
    {
        public int SaveCalls { get; private set; }

        public Task<ErrorOr<Success>> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveCalls++;
            ErrorOr<Success> result = errors.Length == 0 ? Result.Success : errors.ToList();
            return Task.FromResult(result);
        }

        public void ClearTrackedChanges()
        {
        }
    }
}
