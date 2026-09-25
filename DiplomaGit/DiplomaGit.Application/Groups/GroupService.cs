using DiplomaGit.Application.Contracts.Groups.Responses;
using DiplomaGit.Application.Contracts.Users.Responses;
using DiplomaGit.Application.Users.Interfaces;
using DiplomaGit.Domain.Groups;
using ErrorOr;

namespace DiplomaGit.Application.Groups;

public sealed class GroupService(ICurrentUserProvider currentUser, IGroupRepository groups, IUserRepository users)
{
    public static Error NotFound => Error.NotFound("Groups.NotFound", "Группа не найдена.");
    private static Error Forbidden => Error.Forbidden("Groups.Forbidden", "Недостаточно прав для операции с группой.");
    private static Error MemberNotFound => Error.NotFound("Groups.MemberNotFound", "Участник группы не найден.");

    public async Task<ErrorOr<GroupResponse>> CreateAsync(string name, CancellationToken ct)
    {
        var actor = await currentUser.GetAsync(ct);
        if (actor.IsError) return actor.Errors;
        var error = ValidateName(name);
        if (error is not null) return error.Value;
        return await groups.CreateAsync(Group.Create(name, actor.Value.Id), ct);
    }

    public async Task<ErrorOr<GroupListResponse>> ListAsync(string? search, int page, int pageSize, CancellationToken ct)
    {
        var actor = await currentUser.GetAsync(ct);
        if (actor.IsError) return actor.Errors;
        if (page < 1 || pageSize is < 1 or > 100 || (long)(page - 1) * pageSize > int.MaxValue)
            return Error.Validation("Groups.Pagination", "Page должен быть положительным, PageSize — от 1 до 100; смещение не должно превышать Int32.");
        return await groups.ListAsync(actor.Value.Id, search?.Trim(), page, pageSize, ct);
    }

    public async Task<ErrorOr<IReadOnlyCollection<UserGroupMembershipResponse>>> ListUserGroupsAsync(Guid userId, CancellationToken ct)
    {
        var actor = await currentUser.GetAsync(ct);
        if (actor.IsError) return actor.Errors;
        if (actor.Value.Id != userId) return Forbidden;
        return (await groups.ListMembershipsAsync(userId, ct)).ToErrorOr();
    }

    public async Task<ErrorOr<GroupDetailsResponse>> GetAsync(Guid groupId, CancellationToken ct)
    {
        var actor = await currentUser.GetAsync(ct);
        if (actor.IsError) return actor.Errors;
        var group = await groups.GetAsync(groupId, ct);
        if (group is null || !group.Members.Any(m => m.UserId == actor.Value.Id)) return NotFound;
        return GroupMapper.ToDetails(group, await groups.GetMemberNamesAsync(group.Members.Select(m => m.UserId).ToArray(), ct));
    }

    public async Task<ErrorOr<GroupMembershipResponse>> GetMemberAsync(Guid groupId, Guid userId, CancellationToken ct)
    {
        var actor = await currentUser.GetAsync(ct);
        if (actor.IsError) return actor.Errors;
        var group = await groups.GetAsync(groupId, ct);
        if (group is null || !group.Members.Any(m => m.UserId == actor.Value.Id)) return NotFound;
        var member = group.Members.FirstOrDefault(m => m.UserId == userId);
        if (member is null) return MemberNotFound;
        var names = await groups.GetMemberNamesAsync(group.Members.Select(m => m.UserId).ToArray(), ct);
        return GroupMapper.ToMembership(group, member, names[userId]);
    }

    public Task<ErrorOr<GroupResponse>> RenameAsync(Guid id, string name, CancellationToken ct) =>
        ChangeAsync<GroupResponse>(id, Permission.Manage, (g, actor) =>
        {
            var error = ValidateName(name);
            if (error is not null) return error.Value;
            g.Rename(actor, name);
            return GroupMapper.ToResponse(g);
        }, ct);

    public Task<ErrorOr<GroupResponse>> SetVisibilityAsync(Guid id, bool visible, CancellationToken ct) =>
        ChangeAsync<GroupResponse>(id, Permission.Manage, (g, actor) =>
        {
            g.SetMemberDocumentVisibility(actor, visible);
            return GroupMapper.ToResponse(g);
        }, ct);

    public Task<ErrorOr<GroupResponse>> DeleteAsync(Guid id, string confirmationName, CancellationToken ct) =>
        ChangeAsync<GroupResponse>(id, Permission.Admin, (g, actor) =>
        {
            if (!string.Equals(g.Name, confirmationName, StringComparison.Ordinal))
                return Error.Validation("Groups.ConfirmationName", "Введите точное текущее название группы.");
            if (g.Status != GroupLifecycleStatus.Deleting) g.BeginDeletion(actor, confirmationName);
            return GroupMapper.ToResponse(g);
        }, ct, allowDeleting: true);

    public Task<ErrorOr<GroupResponse>> RequestTransferAsync(Guid id, Guid target, CancellationToken ct) =>
        ChangeAsync<GroupResponse>(id, Permission.Admin, (g, actor) =>
        {
            if (!g.Members.Any(m => m.UserId == target)) return MemberNotFound;
            g.RequestAdminTransfer(actor, target);
            return GroupMapper.ToResponse(g);
        }, ct);

    public Task<ErrorOr<GroupResponse>> AcceptTransferAsync(Guid id, CancellationToken ct) =>
        ChangeAsync<GroupResponse>(id, Permission.Recipient, (g, actor) =>
        {
            g.AcceptAdminTransfer(actor);
            return GroupMapper.ToResponse(g);
        }, ct);

    public Task<ErrorOr<GroupResponse>> RejectTransferAsync(Guid id, CancellationToken ct) =>
        ChangeAsync<GroupResponse>(id, Permission.Recipient, (g, actor) =>
        {
            g.RejectAdminTransfer(actor);
            return GroupMapper.ToResponse(g);
        }, ct);

    public Task<ErrorOr<GroupResponse>> CancelTransferAsync(Guid id, CancellationToken ct) =>
        ChangeAsync<GroupResponse>(id, Permission.Admin, (g, actor) =>
        {
            g.CancelAdminTransfer(actor);
            return GroupMapper.ToResponse(g);
        }, ct);

    public async Task<ErrorOr<GroupMembershipResponse>> AddMemberAsync(Guid id, Guid userId, CancellationToken ct)
    {
        var actor = await currentUser.GetAsync(ct);
        if (actor.IsError) return actor.Errors;
        return await groups.MutateAsync<GroupMembershipResponse>(id, async group =>
        {
            var permission = CheckPermission(group, actor.Value.Id, Permission.Manage);
            if (permission is not null) return permission.Value;
            if (userId == Guid.Empty) return Error.Validation("Groups.UserId", "UserId не может быть пустым.");
            var user = await users.GetByIdAsync(userId, false, ct);
            if (user is null) return Error.NotFound("Users.NotFound", "Пользователь не найден.");
            try
            {
                return GroupMapper.ToMembership(group, group.AddMember(actor.Value.Id, userId), user.DisplayName);
            }
            catch (InvalidOperationException exception) { return Conflict(exception.Message); }
        }, ct);
    }

    public async Task<ErrorOr<GroupMembershipResponse>> ChangeRoleAsync(Guid id, Guid userId, GroupRole role, CancellationToken ct)
    {
        var actor = await currentUser.GetAsync(ct);
        if (actor.IsError) return actor.Errors;
        return await groups.MutateAsync<GroupMembershipResponse>(id, async group =>
        {
            var permission = CheckPermission(group, actor.Value.Id, Permission.Manage);
            if (permission is not null) return permission.Value;
            if (!Enum.IsDefined(role)) return Error.Validation("Groups.Role", "Неизвестная роль.");
            var member = group.Members.FirstOrDefault(m => m.UserId == userId);
            if (member is null) return MemberNotFound;
            try { group.ChangeMemberRole(actor.Value.Id, userId, role); }
            catch (InvalidOperationException exception) { return Conflict(exception.Message); }
            var names = await groups.GetMemberNamesAsync(group.Members.Select(m => m.UserId).ToArray(), ct);
            return GroupMapper.ToMembership(group, member, names[userId]);
        }, ct);
    }

    public Task<ErrorOr<Deleted>> RemoveMemberAsync(Guid id, Guid userId, CancellationToken ct) =>
        ChangeAsync<Deleted>(id, Permission.Member, (g, actor) =>
        {
            if (actor != userId && !CanManage(g, actor)) return Forbidden;
            if (!g.Members.Any(m => m.UserId == userId)) return MemberNotFound;
            g.RemoveMember(actor, userId);
            return Result.Deleted;
        }, ct);

    private async Task<ErrorOr<T>> ChangeAsync<T>(Guid id, Permission permission,
        Func<Group, Guid, ErrorOr<T>> change, CancellationToken ct, bool allowDeleting = false)
    {
        var actor = await currentUser.GetAsync(ct);
        if (actor.IsError) return actor.Errors;
        return await groups.MutateAsync<T>(id, group =>
        {
            var error = CheckPermission(group, actor.Value.Id, permission, allowDeleting);
            if (error is not null) return Task.FromResult<ErrorOr<T>>(error.Value);
            try { return Task.FromResult(change(group, actor.Value.Id)); }
            catch (InvalidOperationException exception) { return Task.FromResult<ErrorOr<T>>(Conflict(exception.Message)); }
        }, ct);
    }

    private static Error? ValidateName(string name) =>
        string.IsNullOrWhiteSpace(name) || name.Trim().Length > GroupConstraints.NameMaxLength
            ? Error.Validation("Groups.Name", $"Название должно содержать от 1 до {GroupConstraints.NameMaxLength} символов.")
            : null;

    private static bool CanManage(Group group, Guid actor) => group.AdminUserId == actor
        || group.Members.Any(m => m.UserId == actor && m.Role == GroupRole.Manager);

    private static Error? CheckPermission(Group group, Guid actor, Permission permission, bool allowDeleting = false)
    {
        if (!group.Members.Any(m => m.UserId == actor)) return NotFound;
        if (permission == Permission.Manage && !CanManage(group, actor)
            || permission == Permission.Admin && group.AdminUserId != actor
            || permission == Permission.Recipient && group.PendingAdminUserId is not null && group.PendingAdminUserId != actor)
            return Forbidden;
        if (!allowDeleting && group.Status != GroupLifecycleStatus.Active)
            return Conflict("Группа недоступна для изменений во время удаления.");
        return null;
    }

    private static Error Conflict(string message) => Error.Conflict("Groups.Conflict", message);
    private enum Permission { Member, Manage, Admin, Recipient }
}
