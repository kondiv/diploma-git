using DiplomaGit.Application.Common.Interfaces;
using DiplomaGit.Application.Users.Interfaces;
using Quartz;

namespace DiplomaGit.Users;

[DisallowConcurrentExecution]
public sealed partial class AvatarDeletionJob(
    IAvatarDeletionRepository deletions,
    IAvatarStorage storage,
    IUnitOfWork unitOfWork,
    ILogger<AvatarDeletionJob> logger) : IJob
{
    public async Task Execute(IJobExecutionContext context)
    {
        var pending = await deletions.ListPendingAsync(100, context.CancellationToken);
        foreach (var deletion in pending)
        {
            var deleted = await storage.DeleteAsync(deletion.AvatarKey, context.CancellationToken);
            if (deleted.IsError)
            {
                LogRetry(logger, deletion.Id, deleted.FirstError.Code);
                continue;
            }

            deletions.Remove(deletion);
            var saved = await unitOfWork.SaveChangesAsync(context.CancellationToken);
            if (saved.IsError)
                throw new JobExecutionException(saved.FirstError.Description);
        }
    }

    [LoggerMessage(4001, LogLevel.Warning, "Avatar deletion {DeletionId} will be retried: {ErrorCode}")]
    private static partial void LogRetry(ILogger logger, Guid deletionId, string errorCode);
}
