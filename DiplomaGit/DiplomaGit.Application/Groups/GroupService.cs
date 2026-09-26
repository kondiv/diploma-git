using DiplomaGit.Application.Common.Interfaces;
using DiplomaGit.Application.Contracts.Groups.Requests;
using DiplomaGit.Application.Contracts.Groups.Responses;
using DiplomaGit.Application.Contracts.Users.Responses;
using DiplomaGit.Application.Groups.Validation;
using DiplomaGit.Application.Users.Interfaces;
using DiplomaGit.Domain.Groups;
using ErrorOr;
using FluentValidation;

namespace DiplomaGit.Application.Groups;

public sealed class GroupService(
    ICurrentUserProvider currentUserProvider,
    IGroupRepository groupRepository,
    IUserRepository userRepository,
    IUnitOfWork unitOfWork,
    IValidator<CreateGroupRequest> createGroupValidator,
    IValidator<RenameGroupRequest> renameGroupValidator,
    IValidator<GetGroupsRequest> getGroupsValidator,
    IValidator<DeleteGroupRequest> deleteGroupValidator,
    IValidator<AddGroupMemberRequest> addMemberValidator,
    IValidator<TransferGroupAdministrationRequest> transferAdministrationValidator,
    IValidator<ChangeGroupMemberRoleRequest> changeRoleValidator) : IGroupService
{
    public async Task<ErrorOr<GroupResponse>> CreateAsync(
        CreateGroupRequest request,
        CancellationToken cancellationToken = default)
    {
        var validationErrors = await ValidateAsync(
            createGroupValidator,
            request,
            cancellationToken);

        if (validationErrors.Count > 0)
            return validationErrors;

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
        var validationErrors = await ValidateAsync(
            getGroupsValidator,
            request,
            cancellationToken);

        if (validationErrors.Count > 0)
            return validationErrors;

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

        var membershipError = EnsureMember(
            context.Value.Group,
            context.Value.UserId);

        if (membershipError is not null)
            return membershipError.Value;

        var names = await GetMemberNamesAsync(
            context.Value.Group,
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

        var membershipError = EnsureMember(
            context.Value.Group,
            context.Value.UserId);

        if (membershipError is not null)
            return membershipError.Value;

        var member = context.Value.Group.Members
            .FirstOrDefault(groupMember => groupMember.UserId == userId);

        if (member is null)
            return GroupErrors.MemberNotFound;

        var names = await GetMemberNamesAsync(
            context.Value.Group,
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
        var validationErrors = await ValidateAsync(
            renameGroupValidator,
            request,
            cancellationToken);

        if (validationErrors.Count > 0)
            return validationErrors;

        var context = await GetGroupContextAsync(
            groupId,
            trackChanges: true,
            cancellationToken);

        if (context.IsError)
            return context.Errors;

        var permissionError = EnsureCanManage(
            context.Value.Group,
            context.Value.UserId);

        if (permissionError is not null)
            return permissionError.Value;

        try
        {
            context.Value.Group.Rename(
                context.Value.UserId,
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

        var permissionError = EnsureCanManage(
            context.Value.Group,
            context.Value.UserId);

        if (permissionError is not null)
            return permissionError.Value;

        try
        {
            context.Value.Group.SetMemberDocumentVisibility(
                context.Value.UserId,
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
        var validationErrors = await ValidateAsync(
            deleteGroupValidator,
            request,
            cancellationToken);

        if (validationErrors.Count > 0)
            return validationErrors;

        var context = await GetGroupContextAsync(
            groupId,
            trackChanges: true,
            cancellationToken);

        if (context.IsError)
            return context.Errors;

        if (context.Value.Group.AdminUserId != context.Value.UserId)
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
                context.Value.UserId,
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

    public async Task<ErrorOr<GroupResponse>> RequestTransferAsync(
        Guid groupId,
        TransferGroupAdministrationRequest request,
        CancellationToken cancellationToken = default)
    {
        var validationErrors = await ValidateAsync(
            transferAdministrationValidator,
            request,
            cancellationToken);

        if (validationErrors.Count > 0)
            return validationErrors;

        var context = await GetGroupContextAsync(
            groupId,
            trackChanges: true,
            cancellationToken);

        if (context.IsError)
            return context.Errors;

        if (context.Value.Group.AdminUserId != context.Value.UserId)
            return GroupErrors.Forbidden;

        if (!context.Value.Group.Members.Any(
                member => member.UserId == request.TargetUserId))
        {
            return GroupErrors.MemberNotFound;
        }

        try
        {
            context.Value.Group.RequestAdminTransfer(
                context.Value.UserId,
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

    public async Task<ErrorOr<GroupResponse>> AcceptTransferAsync(
        Guid groupId,
        CancellationToken cancellationToken = default)
    {
        var context = await GetGroupContextAsync(
            groupId,
            trackChanges: true,
            cancellationToken);

        if (context.IsError)
            return context.Errors;

        if (context.Value.Group.PendingAdminUserId is not null
            && context.Value.Group.PendingAdminUserId != context.Value.UserId)
        {
            return GroupErrors.Forbidden;
        }

        try
        {
            context.Value.Group.AcceptAdminTransfer(context.Value.UserId);
        }
        catch (InvalidOperationException exception)
        {
            return GroupErrors.Conflict(exception.Message);
        }

        return await SaveAsync(
            GroupMapper.ToResponse(context.Value.Group),
            cancellationToken);
    }

    public async Task<ErrorOr<GroupResponse>> RejectTransferAsync(
        Guid groupId,
        CancellationToken cancellationToken = default)
    {
        var context = await GetGroupContextAsync(
            groupId,
            trackChanges: true,
            cancellationToken);

        if (context.IsError)
            return context.Errors;

        if (context.Value.Group.PendingAdminUserId is not null
            && context.Value.Group.PendingAdminUserId != context.Value.UserId)
        {
            return GroupErrors.Forbidden;
        }

        try
        {
            context.Value.Group.RejectAdminTransfer(context.Value.UserId);
        }
        catch (InvalidOperationException exception)
        {
            return GroupErrors.Conflict(exception.Message);
        }

        return await SaveAsync(
            GroupMapper.ToResponse(context.Value.Group),
            cancellationToken);
    }

    public async Task<ErrorOr<GroupResponse>> CancelTransferAsync(
        Guid groupId,
        CancellationToken cancellationToken = default)
    {
        var context = await GetGroupContextAsync(
            groupId,
            trackChanges: true,
            cancellationToken);

        if (context.IsError)
            return context.Errors;

        if (context.Value.Group.AdminUserId != context.Value.UserId)
            return GroupErrors.Forbidden;

        try
        {
            context.Value.Group.CancelAdminTransfer(context.Value.UserId);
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
        var validationErrors = await ValidateAsync(
            addMemberValidator,
            request,
            cancellationToken);

        if (validationErrors.Count > 0)
            return validationErrors;

        var context = await GetGroupContextAsync(
            groupId,
            trackChanges: true,
            cancellationToken);

        if (context.IsError)
            return context.Errors;

        var permissionError = EnsureCanManage(
            context.Value.Group,
            context.Value.UserId);

        if (permissionError is not null)
            return permissionError.Value;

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
                context.Value.UserId,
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
        var validationErrors = await ValidateAsync(
            changeRoleValidator,
            request,
            cancellationToken);

        if (validationErrors.Count > 0)
            return validationErrors;

        var context = await GetGroupContextAsync(
            groupId,
            trackChanges: true,
            cancellationToken);

        if (context.IsError)
            return context.Errors;

        var permissionError = EnsureCanManage(
            context.Value.Group,
            context.Value.UserId);

        if (permissionError is not null)
            return permissionError.Value;

        var member = context.Value.Group.Members
            .FirstOrDefault(groupMember => groupMember.UserId == userId);

        if (member is null)
            return GroupErrors.MemberNotFound;

        try
        {
            context.Value.Group.ChangeMemberRole(
                context.Value.UserId,
                userId,
                request.Role);
        }
        catch (InvalidOperationException exception)
        {
            return GroupErrors.Conflict(exception.Message);
        }

        var names = await GetMemberNamesAsync(
            context.Value.Group,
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

        if (context.Value.UserId != userId
            && !CanManage(context.Value.Group, context.Value.UserId))
        {
            return GroupErrors.Forbidden;
        }

        if (!context.Value.Group.Members.Any(member => member.UserId == userId))
            return GroupErrors.MemberNotFound;

        try
        {
            context.Value.Group.RemoveMember(
                context.Value.UserId,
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

        var group = await groupRepository.GetAsync(
            groupId,
            trackChanges,
            cancellationToken);

        return group is null
            ? GroupErrors.NotFound
            : new GroupContext(currentUser.Value.Id, group);
    }

    private async Task<IReadOnlyDictionary<Guid, string>> GetMemberNamesAsync(
        Group group,
        CancellationToken cancellationToken) =>
        await groupRepository.GetMemberNamesAsync(
            group.Members.Select(member => member.UserId).ToArray(),
            cancellationToken);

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

    private static async Task<List<Error>> ValidateAsync<TRequest>(
        IValidator<TRequest> validator,
        TRequest request,
        CancellationToken cancellationToken)
    {
        var result = await validator.ValidateAsync(request, cancellationToken);
        return result.IsValid ? [] : result.ToErrors();
    }

    private static Error? EnsureMember(Group group, Guid userId) =>
        group.Members.Any(member => member.UserId == userId)
            ? null
            : GroupErrors.NotFound;

    private static Error? EnsureCanManage(Group group, Guid userId)
    {
        var membershipError = EnsureMember(group, userId);
        if (membershipError is not null)
            return membershipError;

        return CanManage(group, userId)
            ? null
            : GroupErrors.Forbidden;
    }

    private static bool CanManage(Group group, Guid userId) =>
        group.AdminUserId == userId
        || group.Members.Any(member =>
            member.UserId == userId
            && member.Role == GroupRole.Manager);

    private sealed record GroupContext(Guid UserId, Group Group);
}
