using System.Data;
using DiplomaGit.Application.Common.Errors;
using DiplomaGit.Domain.Users;
using DiplomaGit.Infrastructure.Persistence;
using ErrorOr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace DiplomaGit.UnitTests.Infrastructure.Persistence;

public sealed class UnitOfWorkTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ExecuteCommitsSuccessOrRollsBackBusinessError(bool failOperation)
    {
        // Arrange
        using var fixture = new Fixture();
        fixture.Context.Object.Users.Add(CreateUser());
        var expectedError = Error.Conflict("Test.Conflict", "Test conflict");

        // Act
        var result = await fixture.UnitOfWork.ExecuteAsync<int>(() => Task.FromResult(
            failOperation ? (ErrorOr<int>)expectedError : (ErrorOr<int>)42));

        // Assert
        Assert.Equal(failOperation, result.IsError);
        fixture.Transaction.Verify(transaction => transaction.CommitAsync(It.IsAny<CancellationToken>()),
            failOperation ? Times.Never() : Times.Once());
        fixture.Transaction.Verify(transaction => transaction.RollbackAsync(CancellationToken.None),
            failOperation ? Times.Once() : Times.Never());
        fixture.Context.Verify(context => context.SaveChangesAsync(It.IsAny<CancellationToken>()),
            failOperation ? Times.Never() : Times.Once());
        if (failOperation)
        {
            Assert.Equal(expectedError.Code, result.FirstError.Code);
            Assert.Empty(fixture.Context.Object.ChangeTracker.Entries());
        }
        else
        {
            Assert.Equal(42, result.Value);
        }
    }

    [Fact]
    public async Task SaveConflictRollsBackAndClearsTrackedState()
    {
        // Arrange
        using var fixture = new Fixture();
        fixture.Context.Object.Users.Add(CreateUser());
        fixture.Context.Setup(context => context.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new DbUpdateConcurrencyException("Test conflict"));

        // Act
        var result = await fixture.UnitOfWork.ExecuteAsync<int>(() => Task.FromResult((ErrorOr<int>)1));

        // Assert
        Assert.Equal(PersistenceErrors.ConcurrencyConflict.Code, result.FirstError.Code);
        fixture.Transaction.Verify(transaction => transaction.RollbackAsync(CancellationToken.None), Times.Once());
        fixture.Transaction.Verify(transaction => transaction.CommitAsync(It.IsAny<CancellationToken>()), Times.Never());
        Assert.Empty(fixture.Context.Object.ChangeTracker.Entries());
    }

    [Fact]
    public async Task UnexpectedFailureIsRethrownAfterRollback()
    {
        // Arrange
        using var fixture = new Fixture();
        fixture.Context.Object.Users.Add(CreateUser());

        // Act
        var exception = await Record.ExceptionAsync(() => fixture.UnitOfWork.ExecuteAsync<int>(
            () => throw new InvalidOperationException("Test programmer error")));

        // Assert
        Assert.IsType<InvalidOperationException>(exception);
        fixture.Transaction.Verify(transaction => transaction.RollbackAsync(CancellationToken.None), Times.Once());
        fixture.Transaction.Verify(transaction => transaction.CommitAsync(It.IsAny<CancellationToken>()), Times.Never());
        Assert.Empty(fixture.Context.Object.ChangeTracker.Entries());
    }

    [Fact]
    public async Task InnerSaveDoesNotCommitTheOuterTransactionAndLaterErrorRollsItBack()
    {
        // Arrange
        using var fixture = new Fixture();
        var error = Error.Conflict("Test.AfterSave", "Test failure after save");
        ErrorOr<Success> saved = default;

        // Act
        var result = await fixture.UnitOfWork.ExecuteAsync<int>(async () =>
        {
            saved = await fixture.UnitOfWork.SaveChangesAsync();
            return error;
        });

        // Assert
        Assert.False(saved.IsError);
        Assert.Equal(error.Code, result.FirstError.Code);
        fixture.Context.Verify(context => context.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once());
        fixture.Transaction.Verify(transaction => transaction.CommitAsync(It.IsAny<CancellationToken>()), Times.Never());
        fixture.Transaction.Verify(transaction => transaction.RollbackAsync(CancellationToken.None), Times.Once());
    }

    [Fact]
    public async Task NestedExecutionReturnsAnErrorWithoutStartingAnotherTransaction()
    {
        // Arrange
        using var fixture = new Fixture();

        // Act
        var result = await fixture.UnitOfWork.ExecuteAsync<int>(() =>
            fixture.UnitOfWork.ExecuteAsync<int>(() => Task.FromResult((ErrorOr<int>)1)));

        // Assert
        Assert.Equal(PersistenceErrors.NestedTransaction.Code, result.FirstError.Code);
        fixture.Manager.Verify(manager => manager.BeginTransactionAsync(
            IsolationLevel.Serializable, It.IsAny<CancellationToken>()), Times.Once());
        fixture.Transaction.Verify(transaction => transaction.RollbackAsync(CancellationToken.None), Times.Once());
    }

    private static User CreateUser() => User.Create(
        "https://issuer.test", "subject", "user", "User", "user@example.com", true);

    private sealed class Fixture : IDisposable
    {
        private readonly ServiceProvider _provider;
        private IDbContextTransaction? _currentTransaction;

        public Mock<IRelationalTransactionManager> Manager { get; } = new();
        public Mock<IDbContextTransaction> Transaction { get; } = new();
        public Mock<AppDbContext> Context { get; }
        public UnitOfWork UnitOfWork { get; }

        public Fixture()
        {
            Manager.SetupGet(manager => manager.CurrentTransaction).Returns(() => _currentTransaction);
            Manager.Setup(manager => manager.BeginTransactionAsync(
                    IsolationLevel.Serializable, It.IsAny<CancellationToken>()))
                .Callback(() => _currentTransaction = Transaction.Object)
                .ReturnsAsync(Transaction.Object);
            Transaction.Setup(transaction => transaction.CommitAsync(It.IsAny<CancellationToken>()))
                .Returns(Task.CompletedTask);
            Transaction.Setup(transaction => transaction.RollbackAsync(It.IsAny<CancellationToken>()))
                .Returns(Task.CompletedTask);
            Transaction.Setup(transaction => transaction.DisposeAsync())
                .Callback(() => _currentTransaction = null)
                .Returns(ValueTask.CompletedTask);

            var services = new ServiceCollection();
            services.AddEntityFrameworkNpgsql();
            services.AddSingleton<IDbContextTransactionManager>(Manager.Object);
            _provider = services.BuildServiceProvider();
            var options = new DbContextOptionsBuilder<AppDbContext>()
                .UseNpgsql("Host=localhost;Database=test;Username=test;Password=test")
                .UseInternalServiceProvider(_provider)
                .Options;
            Context = new Mock<AppDbContext>(options) { CallBase = true };
            Context.Setup(context => context.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
            UnitOfWork = new UnitOfWork(Context.Object, NullLogger<UnitOfWork>.Instance);
        }

        public void Dispose()
        {
            Context.Object.Dispose();
            _provider.Dispose();
        }
    }
}
