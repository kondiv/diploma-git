using DiplomaGit.Application.Collaboration;
using DiplomaGit.Domain.Groups;
using DiplomaGit.Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace DiplomaGit.Infrastructure.Persistence.Repositories;

public sealed class InvitationRepository(AppDbContext dbContext) : IInvitationRepository
{
    public Task<GroupInvitation?> GetInvitationAsync(Guid invitationId, CancellationToken cancellationToken) =>
        dbContext.GroupInvitations.SingleOrDefaultAsync(invitation => invitation.Id == invitationId, cancellationToken);

    public Task<GroupInvitation?> GetPendingAsync(Guid groupId, string email, CancellationToken cancellationToken) =>
        dbContext.GroupInvitations.SingleOrDefaultAsync(
            invitation => invitation.GroupId == groupId
                && invitation.NormalizedEmail == email
                && invitation.Status == InvitationStatus.Pending,
            cancellationToken);

    public async Task<IReadOnlyCollection<GroupInvitation>> ListGroupAsync(
        Guid groupId,
        int page,
        int pageSize,
        CancellationToken cancellationToken) =>
        await dbContext.GroupInvitations
            .Where(invitation => invitation.GroupId == groupId)
            .OrderByDescending(invitation => invitation.CreatedAtUtc)
            .ThenBy(invitation => invitation.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToArrayAsync(cancellationToken);

    public async Task<IReadOnlyCollection<GroupInvitation>> ListIncomingAsync(
        User user,
        CancellationToken cancellationToken) =>
        await dbContext.GroupInvitations
            .Where(invitation => invitation.NormalizedEmail == user.NormalizedEmail
                && (invitation.RecipientUserId == user.Id || invitation.RecipientUserId == null))
            .OrderByDescending(invitation => invitation.CreatedAtUtc)
            .ThenBy(invitation => invitation.Id)
            .ToArrayAsync(cancellationToken);

    public async Task<IReadOnlyCollection<GroupInvitation>> ListExpiredAsync(
        DateTime utcNow,
        int batchSize,
        CancellationToken cancellationToken) =>
        await dbContext.GroupInvitations
            .Where(invitation => (invitation.Status == InvitationStatus.Pending
                    || invitation.Status == InvitationStatus.Expired)
                && invitation.ExpiresAtUtc != null
                && invitation.ExpiresAtUtc <= utcNow)
            .OrderBy(invitation => invitation.ExpiresAtUtc)
            .ThenBy(invitation => invitation.Id)
            .Take(batchSize)
            .ToArrayAsync(cancellationToken);

    public void Add(GroupInvitation invitation) => dbContext.GroupInvitations.Add(invitation);

    public void Remove(GroupInvitation invitation) => dbContext.GroupInvitations.Remove(invitation);
}
