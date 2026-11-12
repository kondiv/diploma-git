using DiplomaGit.Domain.Documents;
using DiplomaGit.Domain.Groups;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace DiplomaGit.Infrastructure.Persistence;

/// <summary>Формирует записи outbox для сохранения в одной транзакции с бизнес-изменениями.</summary>
public static class StateChangeCapture
{
    public static async Task<IReadOnlyCollection<StateChange>> CaptureAsync(
        AppDbContext db,
        CancellationToken cancellationToken)
    {
        db.ChangeTracker.DetectChanges();
        var changes = ReadTrackedChanges(db);
        var now = DateTime.UtcNow;
        var result = new List<StateChange>();
        result.AddRange(await CreateCommentChangesAsync(db, now, cancellationToken));
        var affectedGroupIds = changes.GroupIds
            .Concat(changes.DocumentGroupIds)
            .Concat(changes.Invitations.Select(entry => entry.Entity.GroupId))
            .Distinct()
            .ToArray();

        if (affectedGroupIds.Length == 0)
            return result;

        var recipients = await LoadRecipientSnapshotAsync(db, affectedGroupIds, cancellationToken);

        result.AddRange(CreateGroupChanges(changes.GroupIds, recipients, now));
        result.AddRange(await CreateDeletedGroupInvitationChangesAsync(
            db, changes.DeletedGroupIds, now, cancellationToken));
        result.AddRange(CreateDocumentChanges(changes.DocumentGroupIds, recipients, now));
        result.AddRange(await CreateInvitationChangesAsync(
            db, changes.Invitations, recipients, now, cancellationToken));

        return result;
    }

    private static async Task<IReadOnlyCollection<StateChange>> CreateCommentChangesAsync(
        AppDbContext db, DateTime now, CancellationToken cancellationToken)
    {
        var documentIds = ChangedEntries<DocumentComment>(db).Select(entry => entry.Entity.DocumentId)
            .Concat(ChangedEntries<DocumentCommentReply>(db).Select(entry => entry.Entity.DocumentId))
            .Distinct().ToArray();
        if (documentIds.Length == 0)
            return [];

        var documents = await db.Documents.AsNoTracking()
            .Where(document => documentIds.Contains(document.Id)).ToArrayAsync(cancellationToken);
        var result = new List<StateChange>();
        foreach (var document in documents)
        {
            Guid[] recipients;
            if (document.GroupId is { } groupId)
            {
                recipients = await db.GroupMembers.AsNoTracking().Where(member => member.GroupId == groupId)
                    .Select(member => member.UserId).ToArrayAsync(cancellationToken);
            }
            else
            {
                var readers = await db.DocumentUserAccesses.AsNoTracking()
                    .Where(access => access.DocumentId == document.Id && access.CanView)
                    .Select(access => access.UserId).ToArrayAsync(cancellationToken);
                recipients = [document.CreatedByUserId, .. readers];
            }
            result.Add(StateChange.Create(document.GroupId, "DocumentComment", recipients, now, documentId: document.Id));
        }
        return result;
    }

    private static TrackedChanges ReadTrackedChanges(AppDbContext db)
    {
        var groups = ChangedEntries<Group>(db);
        var members = ChangedEntries<GroupMember>(db);
        var documentGroupIds = ChangedEntries<Document>(db)
            .Where(entry => entry.Entity.GroupId.HasValue && ChangesDocumentList(entry))
            .Select(entry => entry.Entity.GroupId!.Value)
            .Distinct()
            .ToArray();
        var groupIds = groups.Select(entry => entry.Entity.Id)
            .Concat(members.Select(entry => entry.Entity.GroupId))
            .Distinct()
            .ToArray();
        var deletedGroupIds = groups
            .Where(entry => entry.State == EntityState.Deleted)
            .Select(entry => entry.Entity.Id)
            .ToArray();

        return new TrackedChanges(groupIds, documentGroupIds, deletedGroupIds, ChangedEntries<GroupInvitation>(db));
    }

    private static EntityEntry<TEntity>[] ChangedEntries<TEntity>(AppDbContext db) where TEntity : class =>
        db.ChangeTracker.Entries<TEntity>()
            .Where(entry => entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .ToArray();

    private static bool ChangesDocumentList(EntityEntry<Document> entry) =>
        entry.State is EntityState.Added or EntityState.Deleted
        || entry.Property(document => document.Title).IsModified;

    private static async Task<RecipientSnapshot> LoadRecipientSnapshotAsync(
        AppDbContext db,
        Guid[] groupIds,
        CancellationToken cancellationToken)
    {
        var membersBeforeSave = await db.GroupMembers.AsNoTracking()
            .Where(member => groupIds.Contains(member.GroupId))
            .ToArrayAsync(cancellationToken);
        var membersAfterSave = membersBeforeSave.ToDictionary(member => member.Id);

        foreach (var entry in db.ChangeTracker.Entries<GroupMember>())
        {
            if (entry.State == EntityState.Deleted)
                membersAfterSave.Remove(entry.Entity.Id);
            else
                membersAfterSave[entry.Entity.Id] = entry.Entity;
        }

        var adminUserIds = await db.Groups.AsNoTracking()
            .Where(group => groupIds.Contains(group.Id))
            .ToDictionaryAsync(group => group.Id, group => group.AdminUserId, cancellationToken);

        foreach (var entry in db.ChangeTracker.Entries<Group>())
            adminUserIds[entry.Entity.Id] = entry.Entity.AdminUserId;

        return new RecipientSnapshot(membersBeforeSave, membersAfterSave.Values.ToArray(), adminUserIds);
    }

    private static IEnumerable<StateChange> CreateGroupChanges(
        Guid[] groupIds,
        RecipientSnapshot snapshot,
        DateTime now)
    {
        foreach (var groupId in groupIds)
        {
            // Исключённым участникам тоже нужен последний сигнал, чтобы закрыть недоступную группу.
            var recipients = snapshot.MembersBeforeSave.Concat(snapshot.MembersAfterSave)
                .Where(member => member.GroupId == groupId)
                .Select(member => member.UserId);

            yield return StateChange.Create(groupId, "Group", recipients, now);
        }
    }

    private static IEnumerable<StateChange> CreateDocumentChanges(
        Guid[] groupIds,
        RecipientSnapshot snapshot,
        DateTime now)
    {
        foreach (var groupId in groupIds)
        {
            var recipients = snapshot.MembersAfterSave
                .Where(member => member.GroupId == groupId)
                .Select(member => member.UserId);

            yield return StateChange.Create(groupId, "Document", recipients, now);
        }
    }

    private static async Task<IReadOnlyCollection<StateChange>> CreateDeletedGroupInvitationChangesAsync(
        AppDbContext db,
        Guid[] deletedGroupIds,
        DateTime now,
        CancellationToken cancellationToken)
    {
        if (deletedGroupIds.Length == 0)
            return [];

        // Приглашения могут удаляться каскадом в SQL, не попадая в ChangeTracker.
        var recipients = await (
            from invitation in db.GroupInvitations.AsNoTracking()
            join user in db.Users.AsNoTracking() on invitation.RecipientUserId equals (Guid?)user.Id
            where deletedGroupIds.Contains(invitation.GroupId)
                && user.EmailVerified && user.NormalizedEmail == invitation.NormalizedEmail
            select new { invitation.GroupId, user.Id })
            .ToArrayAsync(cancellationToken);

        return recipients.GroupBy(recipient => recipient.GroupId)
            .Select(group => StateChange.Create(group.Key, "Invitation", group.Select(recipient => recipient.Id), now))
            .ToArray();
    }

    private static async Task<IReadOnlyCollection<StateChange>> CreateInvitationChangesAsync(
        AppDbContext db,
        EntityEntry<GroupInvitation>[] invitations,
        RecipientSnapshot snapshot,
        DateTime now,
        CancellationToken cancellationToken)
    {
        var result = new List<StateChange>();
        foreach (var entry in invitations)
        {
            var invitation = entry.Entity;
            var recipients = await GetInvitationRecipientsAsync(db, invitation, snapshot, cancellationToken);
            result.Add(StateChange.Create(invitation.GroupId, "Invitation", recipients, now));

            // Отдельный маркер срока не зависит от минутной очистки приглашений.
            if (entry.State != EntityState.Deleted && invitation.Status == InvitationStatus.Pending
                && invitation.ExpiresAtUtc is { } expiry)
            {
                result.Add(StateChange.Create(
                    invitation.GroupId, "Invitation", [], now, dueAt: expiry, invitationId: invitation.Id));
            }
        }

        return result;
    }

    private static async Task<IReadOnlyCollection<Guid>> GetInvitationRecipientsAsync(
        AppDbContext db,
        GroupInvitation invitation,
        RecipientSnapshot snapshot,
        CancellationToken cancellationToken)
    {
        var adminUserId = snapshot.AdminUserIds.GetValueOrDefault(invitation.GroupId);
        var recipients = snapshot.MembersAfterSave
            .Where(member => member.GroupId == invitation.GroupId
                && (member.Role == GroupRole.Manager || member.UserId == adminUserId))
            .Select(member => member.UserId)
            .ToList();

        if (invitation.RecipientUserId is { } recipientId)
        {
            var isVerifiedRecipient = await db.Users.AnyAsync(
                user => user.Id == recipientId && user.EmailVerified
                    && user.NormalizedEmail == invitation.NormalizedEmail,
                cancellationToken);

            if (isVerifiedRecipient)
                recipients.Add(recipientId);
        }

        return recipients;
    }

    private sealed record TrackedChanges(
        Guid[] GroupIds,
        Guid[] DocumentGroupIds,
        Guid[] DeletedGroupIds,
        EntityEntry<GroupInvitation>[] Invitations);

    private sealed record RecipientSnapshot(
        GroupMember[] MembersBeforeSave,
        GroupMember[] MembersAfterSave,
        IReadOnlyDictionary<Guid, Guid> AdminUserIds);
}
