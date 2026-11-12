using System.Data;
using System.Data.Common;
using DiplomaGit.Application.Common.Errors;
using DiplomaGit.Application.Common.Interfaces;
using ErrorOr;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace DiplomaGit.Infrastructure.Persistence;

public sealed class UnitOfWork(AppDbContext dbContext, ILogger<UnitOfWork> logger) : IUnitOfWork
{
    private static readonly Action<ILogger, Exception?> LogSaveFailure = LoggerMessage.Define(
        LogLevel.Error, new EventId(3001, nameof(LogSaveFailure)), "Failed to persist changes to PostgreSQL.");

    private static readonly Action<ILogger, Exception?> LogRollbackFailure = LoggerMessage.Define(
        LogLevel.Error, new EventId(3002, nameof(LogRollbackFailure)), "Failed to roll back a PostgreSQL transaction.");

    public async Task<ErrorOr<Success>> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            return Result.Success;
        }
        catch (Exception exception) when (IsPersistenceException(exception))
        {
            return MapPersistenceError(exception);
        }
    }

    public async Task<ErrorOr<T>> ExecuteAsync<T>(
        Func<Task<ErrorOr<T>>> operation,
        CancellationToken cancellationToken = default)
    {
        if (dbContext.Database.CurrentTransaction != null)
            return PersistenceErrors.NestedTransaction;

        IDbContextTransaction? transaction = null;
        try
        {
            transaction = await dbContext.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
            var result = await operation();
            if (result.IsError)
            {
                await RollbackAndClearAsync(transaction);
                return result;
            }

            var saved = await SaveChangesAsync(cancellationToken);
            if (saved.IsError)
            {
                await RollbackAndClearAsync(transaction);
                return saved.Errors;
            }

            await transaction.CommitAsync(cancellationToken);
            return result;
        }
        catch (Exception exception) when (IsPersistenceException(exception))
        {
            await RollbackAndClearAsync(transaction);
            return MapPersistenceError(exception);
        }
        catch
        {
            await RollbackAndClearAsync(transaction);
            throw;
        }
        finally
        {
            if (transaction != null)
                await transaction.DisposeAsync();
        }
    }

    public void ClearTrackedChanges() => dbContext.ChangeTracker.Clear();

    private async Task RollbackAndClearAsync(IDbContextTransaction? transaction)
    {
        try
        {
            if (transaction != null)
                await transaction.RollbackAsync(CancellationToken.None);
        }
        catch (Exception exception) when (exception is DbException || exception is InvalidOperationException)
        {
            LogRollbackFailure(logger, exception);
        }
        finally
        {
            ClearTrackedChanges();
        }
    }

    private Error MapPersistenceError(Exception exception)
    {
        if (exception is DbUpdateConcurrencyException)
            return PersistenceErrors.ConcurrencyConflict;

        var postgresException = exception as PostgresException ?? exception.InnerException as PostgresException;
        if (postgresException != null)
        {
            if (postgresException.SqlState == PostgresErrorCodes.UniqueViolation
                && postgresException.ConstraintName == "uq_document_comment_replies_request")
                return PersistenceErrors.ConcurrencyConflict;
            if (postgresException.SqlState == PostgresErrorCodes.ForeignKeyViolation
                && postgresException.ConstraintName is "fk_documents_styles_style_id" or "fk_document_templates_styles_style_id")
                return PersistenceErrors.ConcurrencyConflict;
            if (postgresException.SqlState == PostgresErrorCodes.SerializationFailure
                || postgresException.SqlState == PostgresErrorCodes.DeadlockDetected)
                return PersistenceErrors.ConcurrencyConflict;

            if (postgresException.SqlState == PostgresErrorCodes.UniqueViolation)
            {
                if (postgresException.ConstraintName == "ux_users_identity_issuer_identity_subject")
                    return PersistenceErrors.UserProfileAlreadyExists;

                if (postgresException.ConstraintName == "ux_group_members_group_id_manager")
                    return PersistenceErrors.GroupManagerConflict;

                return PersistenceErrors.ConcurrencyConflict;
            }
        }

        LogSaveFailure(logger, exception);
        return PersistenceErrors.SaveFailed;
    }

    private static bool IsPersistenceException(Exception exception) =>
        exception is DbUpdateException || exception is NpgsqlException;
}
