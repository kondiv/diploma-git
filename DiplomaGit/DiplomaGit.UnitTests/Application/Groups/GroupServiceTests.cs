using DiplomaGit.Application.Contracts.Groups.Responses;
using DiplomaGit.Application.Groups;
using DiplomaGit.Application.Users.Interfaces;
using DiplomaGit.Controllers;
using DiplomaGit.Domain.Groups;
using DiplomaGit.Domain.Users;
using ErrorOr;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Moq;
using Xunit;

namespace DiplomaGit.UnitTests.Application.Groups;

public sealed class GroupServiceTests
{
    private readonly User _admin = NewUser("admin");
    private readonly User _member = NewUser("member");
    private readonly Mock<ICurrentUserProvider> _current = new();
    private readonly Mock<IGroupRepository> _repository = new();
    private readonly Mock<IUserRepository> _users = new();
    private readonly Group _group;
    private readonly GroupService _service;

    public GroupServiceTests()
    {
        _group = Group.Create("Test group", _admin.Id);
        _group.AddMember(_admin.Id, _member.Id);
        ActAs(_admin);
        _repository.Setup(r => r.GetAsync(_group.Id, It.IsAny<CancellationToken>())).ReturnsAsync(_group);
        _repository.Setup(r => r.GetMemberNamesAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<Guid, string> { [_admin.Id] = _admin.DisplayName, [_member.Id] = _member.DisplayName });
        ConfigureMutation<GroupResponse>();
        ConfigureMutation<GroupMembershipResponse>();
        ConfigureMutation<Deleted>();
        _service = new GroupService(_current.Object, _repository.Object, _users.Object);
    }

    [Fact]
    public async Task CreateAssignsCreatorAsAdminAndMember()
    {
        _repository.Setup(r => r.CreateAsync(It.IsAny<Group>(), It.IsAny<CancellationToken>()))
            .Returns((Group group, CancellationToken _) =>
            {
                Assert.Equal(_admin.Id, group.AdminUserId);
                Assert.Equal(GroupRole.Member, Assert.Single(group.Members).Role);
                return Task.FromResult<ErrorOr<GroupResponse>>(GroupMapper.ToResponse(group));
            });
        var result = await _service.CreateAsync("  My group  ", default);
        Assert.False(result.IsError);
        Assert.Equal("My group", result.Value.Name);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public async Task CreateRejectsEmptyName(string? name)
    {
        var result = await _service.CreateAsync(name!, default);
        Assert.Equal(ErrorType.Validation, result.FirstError.Type);
        _repository.Verify(r => r.CreateAsync(It.IsAny<Group>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task UnauthenticatedRequestDoesNotAccessGroups()
    {
        _current.Setup(p => p.GetAsync(It.IsAny<CancellationToken>())).ReturnsAsync((ErrorOr<User>)Error.Unauthorized());
        Assert.Equal(ErrorType.Unauthorized, (await _service.GetAsync(_group.Id, default)).FirstError.Type);
        _repository.Verify(r => r.GetAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task OutsiderCannotReadGroupOrMembership()
    {
        ActAs(NewUser("outsider"));
        Assert.Equal(ErrorType.NotFound, (await _service.GetAsync(_group.Id, default)).FirstError.Type);
        Assert.Equal(ErrorType.NotFound, (await _service.GetMemberAsync(_group.Id, _member.Id, default)).FirstError.Type);
    }

    [Fact]
    public async Task DetailsReturnDisplayNames()
    {
        var result = await _service.GetAsync(_group.Id, default);
        Assert.Equal(_member.DisplayName, result.Value.Members.Single(m => m.UserId == _member.Id).Name);
    }

    [Fact]
    public async Task MemberCannotRenameOrChangeRolesEvenForAdminNoOp()
    {
        ActAs(_member);
        Assert.Equal(ErrorType.Forbidden, (await _service.RenameAsync(_group.Id, "new", default)).FirstError.Type);
        Assert.Equal(ErrorType.Forbidden, (await _service.ChangeRoleAsync(_group.Id, _admin.Id, GroupRole.Member, default)).FirstError.Type);
        Assert.Equal("Test group", _group.Name);
    }

    [Fact]
    public async Task AdminCanRenameAndChangeVisibility()
    {
        Assert.Equal("Renamed", (await _service.RenameAsync(_group.Id, "Renamed", default)).Value.Name);
        Assert.True((await _service.SetVisibilityAsync(_group.Id, true, default)).Value.MembersCanViewDocuments);
    }

    [Fact]
    public async Task AddRejectsMissingUserAndDuplicate()
    {
        Assert.Equal(ErrorType.NotFound, (await _service.AddMemberAsync(_group.Id, Guid.NewGuid(), default)).FirstError.Type);
        _users.Setup(r => r.GetByIdAsync(_member.Id, false, It.IsAny<CancellationToken>())).ReturnsAsync(_member);
        Assert.Equal(ErrorType.Conflict, (await _service.AddMemberAsync(_group.Id, _member.Id, default)).FirstError.Type);
    }

    [Fact]
    public async Task AddReturnsNameAndDefaultRoleAndEnforcesFiveMemberLimit()
    {
        for (var i = 0; i < 3; i++)
        {
            var user = NewUser($"user{i}");
            _users.Setup(r => r.GetByIdAsync(user.Id, false, It.IsAny<CancellationToken>())).ReturnsAsync(user);
            var result = await _service.AddMemberAsync(_group.Id, user.Id, default);
            Assert.Equal(user.DisplayName, result.Value.Name);
            Assert.Equal(GroupRole.Member, result.Value.Role);
        }
        var sixth = NewUser("sixth");
        _users.Setup(r => r.GetByIdAsync(sixth.Id, false, It.IsAny<CancellationToken>())).ReturnsAsync(sixth);
        Assert.Equal(ErrorType.Conflict, (await _service.AddMemberAsync(_group.Id, sixth.Id, default)).FirstError.Type);
        Assert.Equal(5, _group.Members.Count);
    }

    [Fact]
    public async Task RoleChangeRejectsUnknownRoleAndMissingMember()
    {
        Assert.Equal(ErrorType.Validation, (await _service.ChangeRoleAsync(_group.Id, _member.Id, (GroupRole)999, default)).FirstError.Type);
        Assert.Equal(ErrorType.NotFound, (await _service.ChangeRoleAsync(_group.Id, Guid.NewGuid(), GroupRole.Member, default)).FirstError.Type);
    }

    [Fact]
    public async Task ManagerCannotDemoteSelfOrDeleteGroup()
    {
        _group.ChangeMemberRole(_admin.Id, _member.Id, GroupRole.Manager);
        ActAs(_member);
        Assert.Equal(ErrorType.Conflict, (await _service.ChangeRoleAsync(_group.Id, _member.Id, GroupRole.Member, default)).FirstError.Type);
        Assert.Equal(ErrorType.Forbidden, (await _service.DeleteAsync(_group.Id, _group.Name, default)).FirstError.Type);
        Assert.Equal(ErrorType.Conflict, (await _service.RemoveMemberAsync(_group.Id, _member.Id, default)).FirstError.Type);
    }

    [Fact]
    public async Task AcceptTransferRequiresRecipientAndResetsRoles()
    {
        _group.ChangeMemberRole(_admin.Id, _member.Id, GroupRole.Manager);
        var request = await _service.RequestTransferAsync(_group.Id, _member.Id, default);
        Assert.Equal(_admin.Id, request.Value.AdminUserId);
        Assert.Equal(ErrorType.Forbidden, (await _service.AcceptTransferAsync(_group.Id, default)).FirstError.Type);
        ActAs(_member);
        var result = await _service.AcceptTransferAsync(_group.Id, default);
        Assert.Equal(_member.Id, result.Value.AdminUserId);
        Assert.Equal(_admin.Id, result.Value.CreatedByUserId);
        Assert.Null(result.Value.PendingAdminUserId);
        Assert.All(_group.Members, m => Assert.Equal(GroupRole.Member, m.Role));
    }

    [Fact]
    public async Task CancelAndRejectTransfersClearPendingRecipient()
    {
        await _service.RequestTransferAsync(_group.Id, _member.Id, default);
        Assert.Null((await _service.CancelTransferAsync(_group.Id, default)).Value.PendingAdminUserId);
        await _service.RequestTransferAsync(_group.Id, _member.Id, default);
        ActAs(_member);
        Assert.Null((await _service.RejectTransferAsync(_group.Id, default)).Value.PendingAdminUserId);
        Assert.Equal(ErrorType.Conflict, (await _service.AcceptTransferAsync(_group.Id, default)).FirstError.Type);
    }

    [Fact]
    public async Task MemberCanLeaveAndPendingTransferIsCancelled()
    {
        await _service.RequestTransferAsync(_group.Id, _member.Id, default);
        ActAs(_member);
        Assert.False((await _service.RemoveMemberAsync(_group.Id, _member.Id, default)).IsError);
        Assert.Single(_group.Members);
        Assert.Null(_group.PendingAdminUserId);
    }

    [Fact]
    public async Task AdminCannotLeave()
    {
        Assert.Equal(ErrorType.Conflict, (await _service.RemoveMemberAsync(_group.Id, _admin.Id, default)).FirstError.Type);
    }

    [Fact]
    public async Task DeletionRequiresExactNameBlocksMutationsAndCanBeRetried()
    {
        Assert.Equal(ErrorType.Validation, (await _service.DeleteAsync(_group.Id, _group.Name + " ", default)).FirstError.Type);
        Assert.Equal(GroupLifecycleStatus.Deleting, (await _service.DeleteAsync(_group.Id, _group.Name, default)).Value.Status);
        Assert.Equal(ErrorType.Conflict, (await _service.RenameAsync(_group.Id, "new", default)).FirstError.Type);
        Assert.False((await _service.DeleteAsync(_group.Id, _group.Name, default)).IsError);
        _group.MarkDeletionFailed();
        Assert.Equal(GroupLifecycleStatus.Deleting, (await _service.DeleteAsync(_group.Id, _group.Name, default)).Value.Status);
    }

    [Fact]
    public async Task AnotherUsersGroupsAreForbidden()
    {
        Assert.Equal(ErrorType.Forbidden, (await _service.ListUserGroupsAsync(_member.Id, default)).FirstError.Type);
        _repository.Verify(r => r.ListMembershipsAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData(0, 20)]
    [InlineData(1, 101)]
    [InlineData(1, 0)]
    [InlineData(int.MaxValue, 100)]
    public async Task PaginationRejectsInvalidBounds(int page, int pageSize)
    {
        Assert.Equal(ErrorType.Validation, (await _service.ListAsync(null, page, pageSize, default)).FirstError.Type);
    }

    [Fact]
    public async Task ListUsesCurrentUserAndQueryPagination()
    {
        _repository.Setup(r => r.ListAsync(_admin.Id, "term", 2, 10, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new GroupListResponse { Items = [], Page = 2, PageSize = 10, TotalCount = 0 });
        Assert.Equal(2, (await _service.ListAsync(" term ", 2, 10, default)).Value.Page);
        Assert.NotNull(typeof(GroupsController).GetCustomAttributes(typeof(AuthorizeAttribute), false).Single());
        Assert.IsType<FromQueryAttribute>(typeof(GroupsController).GetMethod(nameof(GroupsController.GetGroups))!
            .GetParameters()[0].GetCustomAttributes(typeof(FromQueryAttribute), false).Single());
    }

    [Fact]
    public async Task ControllerReturnsCreatedLocationAndValidationProblem()
    {
        _repository.Setup(r => r.CreateAsync(It.IsAny<Group>(), It.IsAny<CancellationToken>()))
            .Returns((Group group, CancellationToken _) => Task.FromResult<ErrorOr<GroupResponse>>(GroupMapper.ToResponse(group)));
        var controller = new GroupsController(_service);
        var created = Assert.IsType<CreatedAtActionResult>(await controller.CreateGroup(new() { Name = "Group" }, default));
        Assert.Equal(nameof(GroupsController.GetGroupById), created.ActionName);
        Assert.Equal(201, created.StatusCode);
        var invalid = Assert.IsType<BadRequestObjectResult>(await controller.CreateGroup(new() { Name = " " }, default));
        Assert.IsType<ValidationProblemDetails>(invalid.Value);
    }

    private void ConfigureMutation<T>() => _repository
        .Setup(r => r.MutateAsync(_group.Id, It.IsAny<Func<Group, Task<ErrorOr<T>>>>(), It.IsAny<CancellationToken>()))
        .Returns((Guid _, Func<Group, Task<ErrorOr<T>>> mutation, CancellationToken _) => mutation(_group));

    private void ActAs(User user) => _current.Setup(p => p.GetAsync(It.IsAny<CancellationToken>())).ReturnsAsync((ErrorOr<User>)user);
    private static User NewUser(string name) => User.Create("https://issuer.test", name, name, name, null, false);
}
