using DiplomaGit.Infrastructure.Persistence;
using DiplomaGit.Domain.Groups;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace DiplomaGit.BackgroundServices;

/// <summary>Resumes persisted deletion requests after process restart.</summary>
public sealed partial class GroupDeletionWorker(IServiceScopeFactory scopes, ILogger<GroupDeletionWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));
        do
        {
            try { await ProcessPendingAsync(stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { return; }
            catch (Exception exception) { LogDeletionFailure(logger, exception); }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    public async Task ProcessPendingAsync(CancellationToken cancellationToken)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var ids = await db.Groups.AsNoTracking().Where(g => g.Status == GroupLifecycleStatus.Deleting)
            .OrderBy(g => g.UpdatedAtUtc).Select(g => g.Id).Take(100).ToArrayAsync(cancellationToken);
        foreach (var id in ids)
        {
            try
            {
                await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
                var group = await db.Groups.FromSqlInterpolated($"SELECT * FROM groups WHERE id = {id} FOR UPDATE")
                    .SingleOrDefaultAsync(cancellationToken);
                if (group?.Status != GroupLifecycleStatus.Deleting) continue;
                // No document persistence exists yet. When it is introduced, complete resumable
                // document transfers here BEFORE deleting the group. Existing styles/members
                // are removed by the database's ON DELETE CASCADE constraints.
                db.Groups.Remove(group);
                await db.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
            catch (Exception exception)
            {
                LogDeletionFailure(logger, exception);
                db.ChangeTracker.Clear();
                await db.Groups.Where(g => g.Id == id && g.Status == GroupLifecycleStatus.Deleting)
                    .ExecuteUpdateAsync(setters => setters
                        .SetProperty(g => g.Status, GroupLifecycleStatus.DeletionFailed)
                        .SetProperty(g => g.UpdatedAtUtc, DateTime.UtcNow), cancellationToken);
            }
            finally { db.ChangeTracker.Clear(); }
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Failed to process pending group deletion.")]
    private static partial void LogDeletionFailure(ILogger logger, Exception exception);
}
