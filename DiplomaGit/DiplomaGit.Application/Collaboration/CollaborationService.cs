using DiplomaGit.Application.Users.Interfaces;
using DiplomaGit.Application.Groups;
using DiplomaGit.Application.Common.Interfaces;
using DiplomaGit.Application.Contracts.Invitations.Requests;
using DiplomaGit.Application.Contracts.Invitations.Responses;
using DiplomaGit.Application.Contracts.Notifications.Requests;
using DiplomaGit.Application.Contracts.Notifications.Responses;
using DiplomaGit.Domain.Groups;
using DiplomaGit.Domain.Notifications;
using DiplomaGit.Domain.Users;
using ErrorOr;

namespace DiplomaGit.Application.Collaboration;

public sealed class CollaborationService(
    ICurrentUserProvider currentUser,
    IInvitationRepository invitationRepository,
    IGroupRepository groupRepository,
    IUserRepository userRepository,
    INotificationRepository notificationRepository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    IInvitationLinkGenerator linkGenerator)
    : ICollaborationService
{

    public Task<ErrorOr<InvitationResponse>> SendAsync(
        Guid groupId,
        SendInvitationRequest request,
        CancellationToken cancellationToken = default) =>
        RunAsync<InvitationResponse>(async user =>
        {
            if (!user.EmailVerified)
                return Users.Errors.UserErrors.EmailVerificationRequired;

            var managed = await ManageAsync(groupId, user, cancellationToken);
            if (managed.IsError)
                return managed.Errors;

            var email = GroupInvitation.NormalizeEmail(request.Email);
            if (user.NormalizedEmail == email || await groupRepository.HasMemberWithEmailAsync(groupId, email, cancellationToken))
                return InvitationErrors.AlreadyMember;

            var recipients = await userRepository.FindVerifiedUsersAsync(email, cancellationToken);
            if (recipients.Count > 1)
                return InvitationErrors.AmbiguousEmail;

            if (recipients.Any(x => managed.Value.EnsureMember(x.Id)))
                return InvitationErrors.AlreadyMember;

            var now = timeProvider.GetUtcNow().UtcDateTime;
            var invitation = await invitationRepository.GetPendingAsync(groupId, email, cancellationToken);
            if (invitation is null)
            {
                invitation = GroupInvitation.Create(groupId, user.Id, request.Email, request.Lifetime, now);
                invitationRepository.Add(invitation);
            }
            else
            {
                invitation.Resend(request.Lifetime, now);
            }
            var recipient = recipients.SingleOrDefault();
            if (recipient != null)
            {
                invitation.Bind(recipient.Id, recipient.Email!);
                await NotifyAsync(invitation, managed.Value.Name, now, cancellationToken);
            }
            return ToResponse(invitation, now);
        }, cancellationToken);

    public Task<ErrorOr<InvitationResponse>> ResendAsync(
        Guid groupId,
        Guid id,
        ResendInvitationRequest request,
        CancellationToken cancellationToken = default) =>
        RunAsync<InvitationResponse>(async user =>
        {
            if (!user.EmailVerified)
                return Users.Errors.UserErrors.EmailVerificationRequired;

            var managed = await ManageAsync(groupId, user, cancellationToken);
            if (managed.IsError)
                return managed.Errors;

            var invitation = await invitationRepository.GetInvitationAsync(id, cancellationToken);
            if (invitation is null || invitation.GroupId != groupId)
                return InvitationErrors.NotFound;

            if (user.NormalizedEmail == invitation.NormalizedEmail
                || await groupRepository.HasMemberWithEmailAsync(groupId, invitation.NormalizedEmail, cancellationToken))
                return InvitationErrors.AlreadyMember;

            var recipients = await userRepository.FindVerifiedUsersAsync(invitation.NormalizedEmail, cancellationToken);
            if (recipients.Count > 1)
                return InvitationErrors.AmbiguousEmail;

            var recipient = recipients.SingleOrDefault();
            if (recipient != null)
            {
                if (managed.Value.EnsureMember(recipient.Id))
                    return InvitationErrors.AlreadyMember;

                invitation.Bind(recipient.Id, recipient.Email!);
            }
            var now = timeProvider.GetUtcNow().UtcDateTime;
            invitation.Resend(request.Lifetime, now);
            await NotifyAsync(invitation, managed.Value.Name, now, cancellationToken);
            return ToResponse(invitation, now);
        }, cancellationToken);

    public Task<ErrorOr<InvitationResponse>> CancelAsync(
        Guid groupId,
        Guid id,
        CancellationToken cancellationToken = default) =>
        RunAsync<InvitationResponse>(async user =>
        {
            var managed = await ManageAsync(groupId, user, cancellationToken);
            if (managed.IsError)
                return managed.Errors;

            var invitation = await invitationRepository.GetInvitationAsync(id, cancellationToken);
            if (invitation is null || invitation.GroupId != groupId)
                return InvitationErrors.NotFound;

            var now = timeProvider.GetUtcNow().UtcDateTime;
            invitation.Cancel(now);
            await DismissNotificationAsync(invitation, now, cancellationToken);
            return ToResponse(invitation, now);
        }, cancellationToken);

    public Task<ErrorOr<InvitationResponse>> RespondAsync(
        Guid id,
        bool accept,
        CancellationToken cancellationToken = default) =>
        RunAsync<InvitationResponse>(async user =>
        {
            var invitation = await invitationRepository.GetInvitationAsync(id, cancellationToken);
            if (invitation is null || !await IsRecipientAsync(invitation, user, cancellationToken))
                return InvitationErrors.NotFound;

            var group = await GetGroupAsync(invitation.GroupId, user.Id, cancellationToken);
            if (group is null || group.Status != GroupLifecycleStatus.Active)
                return InvitationErrors.NotFound;

            var now = timeProvider.GetUtcNow().UtcDateTime;
            if (accept)
            {
                group.AcceptInvitation(invitation, user.Id, user.Email!, now);
            }
            else
            {
                invitation.Reject(user.Id, user.Email!, now);
            }
            await DismissNotificationAsync(invitation, now, cancellationToken);
            return ToResponse(invitation, now);
        }, cancellationToken);

    public Task<ErrorOr<IReadOnlyCollection<InvitationResponse>>> ListGroupAsync(
        Guid groupId,
        GetGroupInvitationsRequest request,
        CancellationToken cancellationToken = default) =>
        RunAsync<IReadOnlyCollection<InvitationResponse>>(async user =>
        {
            var managed = await ManageAsync(groupId, user, cancellationToken);
            if (managed.IsError)
                return managed.Errors;

            var invitations = await invitationRepository.ListGroupAsync(groupId, request.Page, request.PageSize, cancellationToken);
            var utcNow = timeProvider.GetUtcNow().UtcDateTime;

            return ToResponses(invitations, utcNow);
        }, cancellationToken);

    public Task<ErrorOr<IReadOnlyCollection<InvitationResponse>>> ListIncomingAsync(CancellationToken cancellationToken = default) =>
        RunAsync<IReadOnlyCollection<InvitationResponse>>(async user =>
        {
            var invitations = await BindIncomingAsync(user, cancellationToken);
            var utcNow = timeProvider.GetUtcNow().UtcDateTime;

            return ToResponses(invitations, utcNow);
        }, cancellationToken);

    public Task<ErrorOr<NotificationListResponse>> ListAsync(
        GetNotificationsRequest request,
        CancellationToken cancellationToken = default) =>
        RunAsync<NotificationListResponse>(async user =>
        {
            await BindIncomingAsync(user, cancellationToken);
            // Flush inside the transaction so the list includes notifications bound above.
            var saved = await unitOfWork.SaveChangesAsync(cancellationToken);
            if (saved.IsError)
                return saved.Errors;

            return await notificationRepository.ListNotificationsAsync(user.Id, request.Page, request.PageSize, cancellationToken);
        }, cancellationToken);

    public Task<ErrorOr<NotificationResponse>> MarkReadAsync(
        Guid id,
        CancellationToken cancellationToken = default) =>
        RunAsync<NotificationResponse>(async user =>
        {
            var notification = await notificationRepository.GetNotificationAsync(user.Id, id, cancellationToken);
            if (notification is null)
                return InvitationErrors.NotFound;

            notification.MarkRead(timeProvider.GetUtcNow().UtcDateTime);
            return CollaborationMapper.ToNotificationResponse(notification);
        }, cancellationToken);

    public Task<ErrorOr<InvitationResponse>> GetAsync(
        Guid id,
        CancellationToken cancellationToken = default) =>
        RunAsync<InvitationResponse>(async user =>
        {
            var invitation = await invitationRepository.GetInvitationAsync(id, cancellationToken);
            if (invitation is null || !await IsRecipientAsync(invitation, user, cancellationToken))
                return InvitationErrors.NotFound;

            var group = await GetGroupAsync(invitation.GroupId, user.Id, cancellationToken);
            if (group is null)
                return InvitationErrors.NotFound;

            var now = timeProvider.GetUtcNow().UtcDateTime;
            if (invitation.IsActive(now))
            {
                if (group.EnsureMember(user.Id))
                {
                    invitation.Cancel(now);
                    await DismissNotificationAsync(invitation, now, cancellationToken);
                }
                else
                {
                    invitation.Bind(user.Id, user.Email!);
                    await NotifyAsync(invitation, group.Name, now, cancellationToken, refreshExisting: false);
                }
            }
            return ToResponse(invitation, now);
        }, cancellationToken);

    private async Task<Group?> GetGroupAsync(
        Guid groupId,
        Guid currentUserId,
        CancellationToken cancellationToken)
    {
        var context = await groupRepository.GetAsync(
            groupId, currentUserId, trackChanges: true, cancellationToken);

        return context?.Group;
    }

    private ErrorOr<InvitationResponse> ToResponse(GroupInvitation invitation, DateTime utcNow)
    {
        var link = linkGenerator.Create(invitation.Id);
        if (link.IsError)
            return link.Errors;

        return CollaborationMapper.ToInvitationResponse(
            invitation, invitation.EffectiveStatus(utcNow), link.Value);
    }

    private ErrorOr<IReadOnlyCollection<InvitationResponse>> ToResponses(
        IReadOnlyCollection<GroupInvitation> invitations,
        DateTime utcNow)
    {
        var responses = new List<InvitationResponse>();
        foreach (var invitation in invitations)
        {
            var response = ToResponse(invitation, utcNow);
            if (response.IsError)
                return response.Errors;

            responses.Add(response.Value);
        }

        return responses;
    }
    private async Task<ErrorOr<T>> RunAsync<T>(
        Func<User, Task<ErrorOr<T>>> action,
        CancellationToken cancellationToken)
    {
        var user = await currentUser.GetAsync(cancellationToken);
        if (user.IsError)
            return user.Errors;

        return await unitOfWork.ExecuteAsync<T>(async () =>
        {
            try
            {
                return await action(user.Value);
            }
            catch (ArgumentException)
            {
                return InvitationErrors.InvalidRequest;
            }
            catch (InvalidOperationException exception)
            {
                return InvitationErrors.InvalidState(exception.Message);
            }
        }, cancellationToken);
    }

    private async Task<ErrorOr<Group>> ManageAsync(
        Guid groupId,
        User user,
        CancellationToken cancellationToken)
    {
        var group = await GetGroupAsync(groupId, user.Id, cancellationToken);
        if (group is null || !group.EnsureMember(user.Id))
            return InvitationErrors.NotFound;

        if (!group.EnsureCanManage(user.Id))
            return InvitationErrors.Forbidden;

        if (group.Status != GroupLifecycleStatus.Active)
            return InvitationErrors.GroupUnavailable;

        return group;
    }

    private async Task<IReadOnlyCollection<GroupInvitation>> BindIncomingAsync(
        User user,
        CancellationToken cancellationToken)
    {
        if (!user.EmailVerified || user.Email is null)
            return [];

        var invitations = await invitationRepository.ListIncomingAsync(user, cancellationToken);
        var utcNow = timeProvider.GetUtcNow().UtcDateTime;

        foreach (var invitation in invitations.Where(invitation => invitation.IsActive(utcNow)))
        {
            var group = await GetGroupAsync(invitation.GroupId, user.Id, cancellationToken);
            if (group is null)
                continue;

            if (group.EnsureMember(user.Id))
            {
                invitation.Cancel(utcNow);
                if (invitation.RecipientUserId == user.Id)
                    await DismissNotificationAsync(invitation, utcNow, cancellationToken);
                continue;
            }
            if (invitation.RecipientUserId is null)
            {
                var recipients = await userRepository.FindVerifiedUsersAsync(invitation.NormalizedEmail, cancellationToken);
                if (recipients.Count != 1 || recipients.Single().Id != user.Id)
                    continue;

                invitation.Bind(user.Id, user.Email);
            }
            await NotifyAsync(invitation, group.Name, utcNow, cancellationToken, refreshExisting: false);
        }
        return invitations.Where(x => x.RecipientUserId == user.Id).ToArray();
    }

    private async Task NotifyAsync(
        GroupInvitation invitation,
        string groupName,
        DateTime now,
        CancellationToken cancellationToken,
        bool refreshExisting = true)
    {
        if (!invitation.RecipientUserId.HasValue)
            return;
        var title = InvitationMessageTemplates.GroupInvitation(groupName);
        var notification = await notificationRepository.GetNotificationAsync(
            invitation.RecipientUserId.Value,
            InvitationType.GroupInvitation.ToString(),
            invitation.Id,
            cancellationToken);
        if (notification == null)
        {
            notificationRepository.Add(Notification.Create(
                invitation.RecipientUserId.Value,
                InvitationType.GroupInvitation.ToString(),
                invitation.Id,
                title,
                now));
        }
        else if (refreshExisting)
        {
            notification.Refresh(title, now);
        }
    }

    private async Task<bool> IsRecipientAsync(
        GroupInvitation invitation,
        User user,
        CancellationToken cancellationToken)
    {
        if (!user.EmailVerified || user.NormalizedEmail != invitation.NormalizedEmail
            || (invitation.RecipientUserId.HasValue && invitation.RecipientUserId != user.Id))
            return false;

        if (invitation.RecipientUserId is not null)
            return true;

        var recipients = await userRepository.FindVerifiedUsersAsync(invitation.NormalizedEmail, cancellationToken);
        return recipients.Count == 1 && recipients.Single().Id == user.Id;
    }

    private async Task DismissNotificationAsync(
        GroupInvitation invitation,
        DateTime now,
        CancellationToken cancellationToken)
    {
        if (!invitation.RecipientUserId.HasValue)
            return;
        var notification = await notificationRepository.GetNotificationAsync(
            invitation.RecipientUserId.Value,
            InvitationType.GroupInvitation.ToString(),
            invitation.Id,
            cancellationToken);
        notification?.MarkRead(now);
    }
}
