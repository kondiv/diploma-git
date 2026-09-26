using DiplomaGit.Application.Contracts.Groups.Requests;
using DiplomaGit.Application.Contracts.Groups.Responses;
using DiplomaGit.Application.Contracts.Users.Responses;
using ErrorOr;

namespace DiplomaGit.Application.Groups;

public interface IGroupService
{
    Task<ErrorOr<GroupResponse>> CreateAsync(
        CreateGroupRequest request,
        CancellationToken cancellationToken = default);

    Task<ErrorOr<GroupListResponse>> ListAsync(
        GetGroupsRequest request,
        CancellationToken cancellationToken = default);

    Task<ErrorOr<IReadOnlyCollection<UserGroupMembershipResponse>>> ListUserGroupsAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<ErrorOr<GroupDetailsResponse>> GetAsync(
        Guid groupId,
        CancellationToken cancellationToken = default);

    Task<ErrorOr<GroupMembershipResponse>> GetMemberAsync(
        Guid groupId,
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<ErrorOr<GroupResponse>> RenameAsync(
        Guid groupId,
        RenameGroupRequest request,
        CancellationToken cancellationToken = default);

    Task<ErrorOr<GroupResponse>> SetVisibilityAsync(
        Guid groupId,
        UpdateMemberDocumentVisibilityRequest request,
        CancellationToken cancellationToken = default);

    Task<ErrorOr<GroupResponse>> DeleteAsync(
        Guid groupId,
        DeleteGroupRequest request,
        CancellationToken cancellationToken = default);

    Task<ErrorOr<GroupResponse>> RequestAdministrationTransferAsync(
        Guid groupId,
        TransferGroupAdministrationRequest request,
        CancellationToken cancellationToken = default);

    Task<ErrorOr<GroupResponse>> AcceptAdministrationTransferAsync(
        Guid groupId,
        CancellationToken cancellationToken = default);

    Task<ErrorOr<GroupResponse>> RejectAdministrationTransferAsync(
        Guid groupId,
        CancellationToken cancellationToken = default);

    Task<ErrorOr<GroupResponse>> CancelAdministrationTransferAsync(
        Guid groupId,
        CancellationToken cancellationToken = default);

    Task<ErrorOr<GroupMembershipResponse>> AddMemberAsync(
        Guid groupId,
        AddGroupMemberRequest request,
        CancellationToken cancellationToken = default);

    Task<ErrorOr<GroupMembershipResponse>> ChangeRoleAsync(
        Guid groupId,
        Guid userId,
        ChangeGroupMemberRoleRequest request,
        CancellationToken cancellationToken = default);

    Task<ErrorOr<Deleted>> RemoveMemberAsync(
        Guid groupId,
        Guid userId,
        CancellationToken cancellationToken = default);
}
