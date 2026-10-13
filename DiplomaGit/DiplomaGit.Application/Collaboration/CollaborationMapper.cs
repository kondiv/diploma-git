using DiplomaGit.Application.Contracts.Invitations.Responses;
using DiplomaGit.Application.Contracts.Notifications.Responses;
using DiplomaGit.Domain.Groups;
using DiplomaGit.Domain.Notifications;
using Riok.Mapperly.Abstractions;

namespace DiplomaGit.Application.Collaboration;

[Mapper(AutoUserMappings = false, RequiredMappingStrategy = RequiredMappingStrategy.Target)]
public static partial class CollaborationMapper
{
    [MapperIgnoreSource(nameof(GroupInvitation.Status))]
    public static partial InvitationResponse ToInvitationResponse(
        GroupInvitation source,
        InvitationStatus status,
        string invitationUrl);

    public static partial NotificationResponse ToNotificationResponse(Notification source);
}
