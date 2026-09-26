using DiplomaGit.Application.Common.Interfaces;
using DiplomaGit.Application.Contracts.Groups.Requests;
using DiplomaGit.Application.Contracts.Groups.Responses;
using DiplomaGit.Application.Contracts.Users.Responses;
using DiplomaGit.Application.Users.Interfaces;
using DiplomaGit.Domain.Groups;
using ErrorOr;

namespace DiplomaGit.Application.Groups;

public sealed class GroupService(
    ICurrentUserProvider currentUserProvider,
    IGroupRepository groupRepository,
    IUserRepository userRepository,
    IUnitOfWork unitOfWork) : IGroupService
{
    public async Task<ErrorOr<GroupResponse>> CreateAsync(
        CreateGroupRequest request,
        CancellationToken cancellationToken = default)
    {
        var currentUser = await currentUserProvider.GetAsync(cancellationToken);
        if (currentUser.IsError)
            return currentUser.Errors;

        var group = Group.Create(request.Name, currentUser.Value.Id);
        groupRepository.Add(group);

        return await SaveAsync(
            GroupMapper.ToResponse(group),
            cancellationToken);
    }

    public async Task<ErrorOr<GroupListResponse>> ListAsync(
        GetGroupsRequest request,
        CancellationToken cancellationToken = default)
    {
        var currentUser = await currentUserProvider.GetAsync(cancellationToken);
        if (currentUser.IsError)
            return currentUser.Errors;

        return await groupRepository.ListAsync(
            currentUser.Value.Id,
            request.Search?.Trim(),
            request.Page,
            request.PageSize,
            cancellationToken);
    }

    public async Task<ErrorOr<IReadOnlyCollection<UserGroupMembershipResponse>>> ListUserGroupsAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var currentUser = await currentUserProvider.GetAsync(cancellationToken);
        if (currentUser.IsError)
            return currentUser.Errors;

        if (currentUser.Value.Id != userId)
            return GroupErrors.Forbidden;

        var memberships = await groupRepository.ListMembershipsAsync(
            userId,
            cancellationToken);

        return memberships.ToErrorOr();
    }

    public async Task<ErrorOr<GroupDetailsResponse>> GetAsync(
        Guid groupId,
        CancellationToken cancellationToken = default)
    {
        var context = await GetGroupContextAsync(
            groupId,
            trackChanges: false,
            cancellationToken);

        if (context.IsError)
            return context.Errors;

        if (!context.Value.Group.EnsureMember(context.Value.CurrentUserId))
            return GroupErrors.NotFound;

        var names = await groupRepository.GetMemberNamesAsync(
            context.Value.Group.Members.Select(member => member.UserId).ToArray(),
            cancellationToken);

        return GroupMapper.ToDetails(context.Value.Group, names);
    }

    public async Task<ErrorOr<GroupMembershipResponse>> GetMemberAsync(
        Guid groupId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var context = await GetGroupContextAsync(
            groupId,
            trackChanges: false,
            cancellationToken);

        if (context.IsError)
            return context.Errors;

        if (!context.Value.Group.EnsureMember(context.Value.CurrentUserId))
            return GroupErrors.NotFound;

        var member = context.Value.Group.Members
            .FirstOrDefault(groupMember => groupMember.UserId == userId);

        if (member is null)
            return GroupErrors.MemberNotFound;

        var names = await groupRepository.GetMemberNamesAsync(
            context.Value.Group.Members.Select(member => member.UserId).ToArray(),
            cancellationToken);

        return GroupMapper.ToMembership(
            member,
            names[userId],
            userId == context.Value.Group.AdminUserId);
    }

    public async Task<ErrorOr<GroupResponse>> RenameAsync(
        Guid groupId,
        RenameGroupRequest request,
        CancellationToken cancellationToken = default)
    {
        var context = await GetGroupContextAsync(
            groupId,
            trackChanges: true,
            cancellationToken);

        if (context.IsError)
            return context.Errors;

        if (!context.Value.Group.EnsureMember(context.Value.CurrentUserId))
            return GroupErrors.NotFound;

        if (!context.Value.Group.EnsureCanManage(context.Value.CurrentUserId))
            return GroupErrors.Forbidden;

        try
        {
            context.Value.Group.Rename(
                context.Value.CurrentUserId,
                request.Name);
        }
        catch (InvalidOperationException exception)
        {
            return GroupErrors.Conflict(exception.Message);
        }

        return await SaveAsync(
            GroupMapper.ToResponse(context.Value.Group),
            cancellationToken);
    }

    public async Task<ErrorOr<GroupResponse>> SetVisibilityAsync(
        Guid groupId,
        UpdateMemberDocumentVisibilityRequest request,
        CancellationToken cancellationToken = default)
    {
        var context = await GetGroupContextAsync(
            groupId,
            trackChanges: true,
            cancellationToken);

        if (context.IsError)
            return context.Errors;

        if (!context.Value.Group.EnsureMember(context.Value.CurrentUserId))
            return GroupErrors.NotFound;

        if (!context.Value.Group.EnsureCanManage(context.Value.CurrentUserId))
            return GroupErrors.Forbidden;

        try
        {
            context.Value.Group.SetMemberDocumentVisibility(
                context.Value.CurrentUserId,
                request.MembersCanViewDocuments);
        }
        catch (InvalidOperationException exception)
        {
            return GroupErrors.Conflict(exception.Message);
        }

        return await SaveAsync(
            GroupMapper.ToResponse(context.Value.Group),
            cancellationToken);
    }

    public async Task<ErrorOr<GroupResponse>> DeleteAsync(
        Guid groupId,
        DeleteGroupRequest request,
        CancellationToken cancellationToken = default)
    {
        var context = await GetGroupContextAsync(
            groupId,
            trackChanges: true,
            cancellationToken);

        if (context.IsError)
            return context.Errors;

        if (!context.Value.Group.EnsureMember(context.Value.CurrentUserId))
            return GroupErrors.NotFound;

        if (context.Value.Group.AdminUserId != context.Value.CurrentUserId)
            return GroupErrors.Forbidden;

        if (!string.Equals(
                context.Value.Group.Name,
                request.ConfirmationName,
                StringComparison.Ordinal))
        {
            return Error.Validation(
                "Groups.ConfirmationName",
                "Введите точное текущее название группы.");
        }

        try
        {
            context.Value.Group.BeginDeletion(
                context.Value.CurrentUserId,
                request.ConfirmationName);
        }
        catch (InvalidOperationException exception)
        {
            return GroupErrors.Conflict(exception.Message);
        }

        var response = GroupMapper.ToResponse(context.Value.Group);
        groupRepository.Remove(context.Value.Group);

        return await SaveAsync(response, cancellationToken);
    }

    public async Task<ErrorOr<GroupResponse>> RequestAdministrationTransferAsync(
        Guid groupId,
        TransferGroupAdministrationRequest request,
        CancellationToken cancellationToken = default)
    {
        var context = await GetGroupContextAsync(
            groupId,
            trackChanges: true,
            cancellationToken);

        if (context.IsError)
            return context.Errors;

        if (!context.Value.Group.EnsureMember(context.Value.CurrentUserId))
            return GroupErrors.NotFound;

        if (context.Value.Group.AdminUserId != context.Value.CurrentUserId)
            return GroupErrors.Forbidden;

        if (!context.Value.Group.Members.Any(
                member => member.UserId == request.TargetUserId))
        {
            return GroupErrors.MemberNotFound;
        }

        try
        {
            context.Value.Group.RequestAdminTransfer(
                context.Value.CurrentUserId,
                request.TargetUserId);
        }
        catch (InvalidOperationException exception)
        {
            return GroupErrors.Conflict(exception.Message);
        }

        return await SaveAsync(
            GroupMapper.ToResponse(context.Value.Group),
            cancellationToken);
    }

    public async Task<ErrorOr<GroupResponse>> AcceptAdministrationTransferAsync(
        Guid groupId,
        CancellationToken cancellationToken = default)
    {
        var context = await GetGroupContextAsync(
            groupId,
            trackChanges: true,
            cancellationToken);

        if (context.IsError)
            return context.Errors;

        if (!context.Value.Group.EnsureMember(context.Value.CurrentUserId))
            return GroupErrors.NotFound;

        if (context.Value.Group.PendingAdminUserId is not null
            && context.Value.Group.PendingAdminUserId != context.Value.CurrentUserId)
        {
            return GroupErrors.Forbidden;
        }

        try
        {
            context.Value.Group.AcceptAdminTransfer(context.Value.CurrentUserId);
        }
        catch (InvalidOperationException exception)
        {
            return GroupErrors.Conflict(exception.Message);
        }

        return await SaveAsync(
            GroupMapper.ToResponse(context.Value.Group),
            cancellationToken);
    }

    public async Task<ErrorOr<GroupResponse>> RejectAdministrationTransferAsync(
        Guid groupId,
        CancellationToken cancellationToken = default)
    {
        var context = await GetGroupContextAsync(
            groupId,
            trackChanges: true,
            cancellationToken);

        if (context.IsError)
            return context.Errors;

        if (!context.Value.Group.EnsureMember(context.Value.CurrentUserId))
            return GroupErrors.NotFound;

        if (context.Value.Group.PendingAdminUserId is not null
            && context.Value.Group.PendingAdminUserId != context.Value.CurrentUserId)
        {
            return GroupErrors.Forbidden;
        }

        try
        {
            context.Value.Group.RejectAdminTransfer(context.Value.CurrentUserId);
        }
        catch (InvalidOperationException exception)
        {
            return GroupErrors.Conflict(exception.Message);
        }

        return await SaveAsync(
            GroupMapper.ToResponse(context.Value.Group),
            cancellationToken);
    }

    public async Task<ErrorOr<GroupResponse>> CancelAdministrationTransferAsync(
        Guid groupId,
        CancellationToken cancellationToken = default)
    {
        var context = await GetGroupContextAsync(
            groupId,
            trackChanges: true,
            cancellationToken);

        if (context.IsError)
            return context.Errors;

        if (!context.Value.Group.EnsureMember(context.Value.CurrentUserId))
            return GroupErrors.NotFound;

        if (context.Value.Group.AdminUserId != context.Value.CurrentUserId)
            return GroupErrors.Forbidden;

        try
        {
            context.Value.Group.CancelAdminTransfer(context.Value.CurrentUserId);
        }
        catch (InvalidOperationException exception)
        {
            return GroupErrors.Conflict(exception.Message);
        }

        return await SaveAsync(
            GroupMapper.ToResponse(context.Value.Group),
            cancellationToken);
    }

    public async Task<ErrorOr<GroupMembershipResponse>> AddMemberAsync(
        Guid groupId,
        AddGroupMemberRequest request,
        CancellationToken cancellationToken = default)
    {
        var context = await GetGroupContextAsync(
            groupId,
            trackChanges: true,
            cancellationToken);

        if (context.IsError)
            return context.Errors;

        if (!context.Value.Group.EnsureMember(context.Value.CurrentUserId))
            return GroupErrors.NotFound;

        if (!context.Value.Group.EnsureCanManage(context.Value.CurrentUserId))
            return GroupErrors.Forbidden;

        var user = await userRepository.GetByIdAsync(
            request.UserId,
            trackChanges: false,
            cancellationToken);

        if (user is null)
            return GroupErrors.UserNotFound;

        GroupMember member;

        try
        {
            member = context.Value.Group.AddMember(
                context.Value.CurrentUserId,
                request.UserId);
        }
        catch (InvalidOperationException exception)
        {
            return GroupErrors.Conflict(exception.Message);
        }

        var response = GroupMapper.ToMembership(
            member,
            user.DisplayName,
            isAdmin: false);

        return await SaveAsync(response, cancellationToken);
    }

    public async Task<ErrorOr<GroupMembershipResponse>> ChangeRoleAsync(
        Guid groupId,
        Guid userId,
        ChangeGroupMemberRoleRequest request,
        CancellationToken cancellationToken = default)
    {
        var context = await GetGroupContextAsync(
            groupId,
            trackChanges: true,
            cancellationToken);

        if (context.IsError)
            return context.Errors;

        if (!context.Value.Group.EnsureMember(context.Value.CurrentUserId))
            return GroupErrors.NotFound;

        if (!context.Value.Group.EnsureCanManage(context.Value.CurrentUserId))
            return GroupErrors.Forbidden;

        var member = context.Value.Group.Members
            .FirstOrDefault(groupMember => groupMember.UserId == userId);

        if (member is null)
            return GroupErrors.MemberNotFound;

        try
        {
            context.Value.Group.ChangeMemberRole(
                context.Value.CurrentUserId,
                userId,
                request.Role);
        }
        catch (InvalidOperationException exception)
        {
            return GroupErrors.Conflict(exception.Message);
        }

        var names = await groupRepository.GetMemberNamesAsync(
            context.Value.Group.Members.Select(member => member.UserId).ToArray(),
            cancellationToken);

        var response = GroupMapper.ToMembership(
            member,
            names[userId],
            userId == context.Value.Group.AdminUserId);

        return await SaveAsync(response, cancellationToken);
    }

    public async Task<ErrorOr<Deleted>> RemoveMemberAsync(
        Guid groupId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var context = await GetGroupContextAsync(
            groupId,
            trackChanges: true,
            cancellationToken);

        if (context.IsError)
            return context.Errors;

        if (!context.Value.Group.EnsureMember(context.Value.CurrentUserId))
            return GroupErrors.NotFound;

        if (context.Value.CurrentUserId != userId
            && !context.Value.Group.CanManage(context.Value.CurrentUserId))
        {
            return GroupErrors.Forbidden;
        }

        if (!context.Value.Group.Members.Any(member => member.UserId == userId))
            return GroupErrors.MemberNotFound;

        try
        {
            context.Value.Group.RemoveMember(
                context.Value.CurrentUserId,
                userId);
        }
        catch (InvalidOperationException exception)
        {
            return GroupErrors.Conflict(exception.Message);
        }

        return await SaveAsync(Result.Deleted, cancellationToken);
    }

    private async Task<ErrorOr<GroupContext>> GetGroupContextAsync(
        Guid groupId,
        bool trackChanges,
        CancellationToken cancellationToken)
    {
        var currentUser = await currentUserProvider.GetAsync(cancellationToken);
        if (currentUser.IsError)
            return currentUser.Errors;

        var context = await groupRepository.GetAsync(
            groupId,
            currentUser.Value.Id,
            trackChanges,
            cancellationToken);

        return context is null
            ? GroupErrors.NotFound
            : context;
    }

    private async Task<ErrorOr<T>> SaveAsync<T>(
        T response,
        CancellationToken cancellationToken)
    {
        var saveResult = await unitOfWork.SaveChangesAsync(cancellationToken);
        if (!saveResult.IsError)
            return response;

        unitOfWork.ClearTrackedChanges();
        return saveResult.Errors;
    }
}
