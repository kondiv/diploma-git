using DiplomaGit.Application.Common.Errors;
using DiplomaGit.Application.Common.Interfaces;
using DiplomaGit.Domain.Documents;
using DiplomaGit.Domain.Groups;
using DiplomaGit.Domain.Users;
using ErrorOr;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace DiplomaGit.Infrastructure.Persistence;

public class AppDbContext : DbContext, IUnitOfWork
{
    private static readonly Action<ILogger, Exception?> LogSaveFailure = LoggerMessage.Define(
        LogLevel.Error,
        new EventId(3001, nameof(LogSaveFailure)),
        "Failed to persist changes to PostgreSQL.");

    private readonly ILogger<AppDbContext> _logger;

    public DbSet<Group> Groups => Set<Group>();

    public DbSet<Document> Documents => Set<Document>();

    public DbSet<DocumentUserAccess> DocumentUserAccesses => Set<DocumentUserAccess>();

    public DbSet<DocumentShareLink> DocumentShareLinks => Set<DocumentShareLink>();

    public DbSet<DocumentTemplate> DocumentTemplates => Set<DocumentTemplate>();

    public DbSet<DocumentStyle> DocumentStyles => Set<DocumentStyle>();
    
    public DbSet<GroupMember> GroupMembers => Set<GroupMember>();

    public DbSet<User> Users => Set<User>();
    
    public AppDbContext(
        DbContextOptions<AppDbContext> options,
        ILogger<AppDbContext> logger)
        : base(options)
    {
        _logger = logger;
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);
    }

    async Task<ErrorOr<Success>> IUnitOfWork.SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await SaveChangesAsync(cancellationToken);
            return Result.Success;
        }
        catch (DbUpdateConcurrencyException)
        {
            return PersistenceErrors.ConcurrencyConflict;
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation,
                ConstraintName: "ux_users_identity_issuer_identity_subject"
            })
        {
            return PersistenceErrors.UserProfileAlreadyExists;
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation,
                ConstraintName: "ux_group_members_group_id_manager"
            })
        {
            return PersistenceErrors.GroupManagerConflict;
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation,
                ConstraintName: "pk_user_access"
            })
        {
            return PersistenceErrors.ConcurrencyConflict;
        }
        catch (DbUpdateException exception)
        {
            LogSaveFailure(_logger, exception);
            return PersistenceErrors.SaveFailed;
        }
    }

    void IUnitOfWork.ClearTrackedChanges() => ChangeTracker.Clear();
}
