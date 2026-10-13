using DiplomaGit.Application.Collaboration;
using Quartz;

namespace DiplomaGit.Notifications;

/// <summary>Удаляет истёкшие ожидающие приглашения; доставка уведомлений выполняется другой джобой.</summary>
[DisallowConcurrentExecution]
public sealed class ExpiredInvitationsCleanupJob(IInvitationCleanupService cleanup) : IJob
{
    public async Task Execute(IJobExecutionContext context)
    {
        var result = await cleanup.DeleteExpiredAsync(context.CancellationToken);

        if (result.IsError)
            throw new JobExecutionException(result.FirstError.Description);
    }
}
