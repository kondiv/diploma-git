using DiplomaGit.Domain.Groups;
using DiplomaGit.Infrastructure.Persistence;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Quartz;

namespace DiplomaGit.Notifications;

[DisallowConcurrentExecution]
public sealed class StateChangeDeliveryJob(
    AppDbContext db,
    IHubContext<NotificationsHub> hub,
    TimeProvider timeProvider) : IJob
{
    public async Task Execute(IJobExecutionContext context)
    {
        var cancellationToken = context.CancellationToken;
        // Drain multiple batches so the interval does not add two seconds per hundred events.
        var started = timeProvider.GetTimestamp();
        do
        {
            var now = timeProvider.GetUtcNow().UtcDateTime;
            var pending = await db.StateChanges.Where(x => x.DueAtUtc <= now)
                .OrderBy(x => x.DueAtUtc).ThenBy(x => x.Id).Take(100).ToArrayAsync(cancellationToken);
            if (pending.Length == 0)
                return;

            foreach (var change in pending)
            {
                var recipients = change.Recipients;
                if (change.InvitationId is { } invitationId)
                {
                    var invitation = await db.GroupInvitations.AsNoTracking()
                        .SingleOrDefaultAsync(x => x.Id == invitationId, cancellationToken);
                    // Deleted, completed and extended invitations invalidate the old expiry marker.
                    if (invitation is null || invitation.Status != InvitationStatus.Pending
                        || invitation.ExpiresAtUtc != change.DueAtUtc)
                    {
                        db.StateChanges.Remove(change);
                        continue;
                    }
                    recipients = await ExpiryRecipientsAsync(invitation, cancellationToken);
                }
                else if (change.Kind == "DocumentComment")
                {
                    recipients = await CommentRecipientsAsync(change, cancellationToken);
                }
                else if (change.Kind == "Document")
                {
                    recipients = await db.GroupMembers.AsNoTracking()
                        .Where(x => x.GroupId == change.GroupId && recipients.Contains(x.UserId))
                        .Select(x => x.UserId).ToArrayAsync(cancellationToken);
                }

                foreach (var userId in recipients.Distinct())
                    await hub.Clients.Group(NotificationsHub.UserGroup(userId)).SendAsync(
                        "StateChanged", new StateChangedEvent(change.Id, change.Kind, change.DueAtUtc), cancellationToken);

                db.StateChanges.Remove(change);
            }

            // Failure leaves durable rows for retry; a crash after send can produce duplicates.
            await db.SaveChangesAsync(cancellationToken);
            if (pending.Length < 100)
                return;
        } while (timeProvider.GetElapsedTime(started) < TimeSpan.FromSeconds(2));
    }

    private async Task<Guid[]> CommentRecipientsAsync(StateChange change, CancellationToken cancellationToken)
    {
        var document = await db.Documents.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == change.DocumentId, cancellationToken);
        if (document is null)
            return [];
        if (document.GroupId is { } groupId)
            return await (from member in db.GroupMembers.AsNoTracking()
                join team in db.Groups.AsNoTracking() on member.GroupId equals team.Id
                where member.GroupId == groupId && change.Recipients.Contains(member.UserId)
                    && (member.UserId == document.CreatedByUserId || member.UserId == team.AdminUserId
                        || member.Role == GroupRole.Manager || member.Role == GroupRole.Reviewer || team.MembersCanViewDocuments)
                select member.UserId).ToArrayAsync(cancellationToken);

        var readers = await db.DocumentUserAccesses.AsNoTracking()
            .Where(x => x.DocumentId == document.Id && x.CanView && change.Recipients.Contains(x.UserId))
            .Select(x => x.UserId).ToListAsync(cancellationToken);
        if (change.Recipients.Contains(document.CreatedByUserId))
            readers.Add(document.CreatedByUserId);
        return readers.Distinct().ToArray();
    }

    private async Task<Guid[]> ExpiryRecipientsAsync(GroupInvitation invitation, CancellationToken cancellationToken)
    {
        var recipients = await (from member in db.GroupMembers.AsNoTracking()
            join team in db.Groups.AsNoTracking() on member.GroupId equals team.Id
            where team.Id == invitation.GroupId && (member.UserId == team.AdminUserId || member.Role == GroupRole.Manager)
            select member.UserId).ToListAsync(cancellationToken);
        if (invitation.RecipientUserId is { } recipientId && await db.Users.AnyAsync(
                x => x.Id == recipientId && x.EmailVerified && x.NormalizedEmail == invitation.NormalizedEmail, cancellationToken))
            recipients.Add(recipientId);
        return recipients.Distinct().ToArray();
    }
}

public sealed record StateChangedEvent(Guid Id, string Kind, DateTime ChangedAtUtc);
