using DiplomaGit.Application.Common.Interfaces;
using DiplomaGit.Application.Contracts.Groups.Requests;
using DiplomaGit.Application.Contracts.Groups.Responses;
using DiplomaGit.Application.Groups;
using DiplomaGit.Application.Groups.Validation;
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
    private readonly Mock<ICurrentUserProvider> _currentUserProvider = new();
    private readonly Mock<IGroupRepository> _groupRepository = new();
    private readonly Mock<IUserRepository> _userRepository = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();
    private readonly Group _group;
    private readonly GroupService _service;

    public GroupServiceTests()
    {
        _group = Group.Create("Test group", _admin.Id);
        _group.AddMember(_admin.Id, _member.Id);

        ActAs(_admin);

        _groupRepository
            .Setup(repository => repository.GetAsync(
                _group.Id,
                It.IsAny<Guid>(),
                It.IsAny<bool>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid _, Guid currentUserId, bool _, CancellationToken _) =>
                new GroupContext(currentUserId, _group));

        _groupRepository
            .Setup(repository => repository.GetMemberNamesAsync(
                It.IsAny<IReadOnlyCollection<Guid>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<Guid, string>
            {
                [_admin.Id] = _admin.DisplayName,
                [_member.Id] = _member.DisplayName
            });

        _unitOfWork
            .Setup(unitOfWork => unitOfWork.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync((ErrorOr<Success>)Result.Success);

        _service = new GroupService(
            _currentUserProvider.Object,
            _groupRepository.Object,
            _userRepository.Object,
            _unitOfWork.Object);
    }

    [Fact]
    public async Task CreateAssignsCreatorAsAdminAndMember()
    {
        Group? addedGroup = null;
        _groupRepository
            .Setup(repository => repository.Add(It.IsAny<Group>()))
            .Callback<Group>(group => addedGroup = group);

        var result = await _service.CreateAsync(new CreateGroupRequest
        {
            Name = "  My group  "
        });

        Assert.False(result.IsError);
        Assert.Equal("My group", result.Value.Name);
        Assert.NotNull(addedGroup);
        Assert.Equal(_admin.Id, addedGroup.AdminUserId);
        Assert.Equal(GroupRole.Member, Assert.Single(addedGroup.Members).Role);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public async Task CreateRejectsEmptyName(string? name)
    {
        var validator = new CreateGroupRequestValidator();
        var result = await validator.ValidateAsync(new CreateGroupRequest
        {
            Name = name!
        });

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, failure => failure.ErrorCode == "Groups.Name");
        _groupRepository.Verify(
            repository => repository.Add(It.IsAny<Group>()),
            Times.Never);
    }

    [Fact]
    public async Task UnauthenticatedRequestDoesNotAccessGroups()
    {
        _currentUserProvider
            .Setup(provider => provider.GetAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync((ErrorOr<User>)Error.Unauthorized());

        var result = await _service.GetAsync(_group.Id);

        Assert.Equal(ErrorType.Unauthorized, result.FirstError.Type);
        _groupRepository.Verify(
            repository => repository.GetAsync(
                It.IsAny<Guid>(),
                It.IsAny<Guid>(),
                It.IsAny<bool>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task OutsiderCannotReadGroupOrMembership()
    {
        ActAs(NewUser("outsider"));

        Assert.Equal(
            ErrorType.NotFound,
            (await _service.GetAsync(_group.Id)).FirstError.Type);

        Assert.Equal(
            ErrorType.NotFound,
            (await _service.GetMemberAsync(_group.Id, _member.Id)).FirstError.Type);
    }

    [Fact]
    public async Task DetailsReturnDisplayNames()
    {
        var result = await _service.GetAsync(_group.Id);

        Assert.Equal(
            _member.DisplayName,
            result.Value.Members.Single(member => member.UserId == _member.Id).Name);
    }

    [Fact]
    public async Task GetMemberReturnsNotFoundForUserOutsideGroup()
    {
        var result = await _service.GetMemberAsync(_group.Id, Guid.NewGuid());

        Assert.Equal(ErrorType.NotFound, result.FirstError.Type);
        Assert.Equal("Groups.MemberNotFound", result.FirstError.Code);
    }

    [Fact]
    public async Task MemberCannotRenameOrChangeRoles()
    {
        ActAs(_member);

        var renameResult = await _service.RenameAsync(
            _group.Id,
            new RenameGroupRequest { Name = "new" });

        var roleResult = await _service.ChangeRoleAsync(
            _group.Id,
            _admin.Id,
            new ChangeGroupMemberRoleRequest { Role = GroupRole.Member });

        Assert.Equal(ErrorType.Forbidden, renameResult.FirstError.Type);
        Assert.Equal(ErrorType.Forbidden, roleResult.FirstError.Type);
        Assert.Equal("Test group", _group.Name);
    }

    [Fact]
    public async Task AdminCanRenameAndChangeVisibility()
    {
        var renameResult = await _service.RenameAsync(
            _group.Id,
            new RenameGroupRequest { Name = "Renamed" });

        var visibilityResult = await _service.SetVisibilityAsync(
            _group.Id,
            new UpdateMemberDocumentVisibilityRequest
            {
                MembersCanViewDocuments = true
            });

        Assert.Equal("Renamed", renameResult.Value.Name);
        Assert.True(visibilityResult.Value.MembersCanViewDocuments);
    }

    [Fact]
    public async Task AddRejectsMissingUserAndDuplicate()
    {
        var missingResult = await _service.AddMemberAsync(
            _group.Id,
            new AddGroupMemberRequest { UserId = Guid.NewGuid() });

        _userRepository
            .Setup(repository => repository.GetByIdAsync(
                _member.Id,
                false,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(_member);

        var duplicateResult = await _service.AddMemberAsync(
            _group.Id,
            new AddGroupMemberRequest { UserId = _member.Id });

        Assert.Equal(ErrorType.NotFound, missingResult.FirstError.Type);
        Assert.Equal(ErrorType.Conflict, duplicateResult.FirstError.Type);
    }

    [Fact]
    public async Task AddReturnsNameAndDefaultRoleAndEnforcesMemberLimit()
    {
        for (var index = 0; index < 3; index++)
        {
            var user = NewUser($"user{index}");
            _userRepository
                .Setup(repository => repository.GetByIdAsync(
                    user.Id,
                    false,
                    It.IsAny<CancellationToken>()))
                .ReturnsAsync(user);

            var result = await _service.AddMemberAsync(
                _group.Id,
                new AddGroupMemberRequest { UserId = user.Id });

            Assert.Equal(user.DisplayName, result.Value.Name);
            Assert.Equal(GroupRole.Member, result.Value.Role);
        }

        var sixthUser = NewUser("sixth");
        _userRepository
            .Setup(repository => repository.GetByIdAsync(
                sixthUser.Id,
                false,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(sixthUser);

        var limitResult = await _service.AddMemberAsync(
            _group.Id,
            new AddGroupMemberRequest { UserId = sixthUser.Id });

        Assert.Equal(ErrorType.Conflict, limitResult.FirstError.Type);
        Assert.Equal(5, _group.Members.Count);
    }

    [Fact]
    public async Task RoleChangeRejectsUnknownRoleAndMissingMember()
    {
        var validator = new ChangeGroupMemberRoleRequestValidator();
        var invalidRoleResult = await validator.ValidateAsync(
            new ChangeGroupMemberRoleRequest { Role = (GroupRole)999 });

        var missingMemberResult = await _service.ChangeRoleAsync(
            _group.Id,
            Guid.NewGuid(),
            new ChangeGroupMemberRoleRequest { Role = GroupRole.Member });

        Assert.False(invalidRoleResult.IsValid);
        Assert.Contains(
            invalidRoleResult.Errors,
            failure => failure.ErrorCode == "Groups.Role");
        Assert.Equal(ErrorType.NotFound, missingMemberResult.FirstError.Type);
    }

    [Fact]
    public async Task ManagerCannotDemoteSelfOrDeleteGroup()
    {
        _group.ChangeMemberRole(_admin.Id, _member.Id, GroupRole.Manager);
        ActAs(_member);

        var roleResult = await _service.ChangeRoleAsync(
            _group.Id,
            _member.Id,
            new ChangeGroupMemberRoleRequest { Role = GroupRole.Member });

        var deleteResult = await _service.DeleteAsync(
            _group.Id,
            new DeleteGroupRequest { ConfirmationName = _group.Name });

        var leaveResult = await _service.RemoveMemberAsync(
            _group.Id,
            _member.Id);

        Assert.Equal(ErrorType.Conflict, roleResult.FirstError.Type);
        Assert.Equal(ErrorType.Forbidden, deleteResult.FirstError.Type);
        Assert.Equal(ErrorType.Conflict, leaveResult.FirstError.Type);
    }

    [Fact]
    public async Task AcceptTransferRequiresRecipientAndResetsRoles()
    {
        _group.ChangeMemberRole(_admin.Id, _member.Id, GroupRole.Manager);

        var requestResult = await _service.RequestAdministrationTransferAsync(
            _group.Id,
            new TransferGroupAdministrationRequest { TargetUserId = _member.Id });

        var wrongRecipientResult = await _service.AcceptAdministrationTransferAsync(_group.Id);

        ActAs(_member);
        var acceptResult = await _service.AcceptAdministrationTransferAsync(_group.Id);

        Assert.Equal(_admin.Id, requestResult.Value.AdminUserId);
        Assert.Equal(ErrorType.Forbidden, wrongRecipientResult.FirstError.Type);
        Assert.Equal(_member.Id, acceptResult.Value.AdminUserId);
        Assert.Equal(_admin.Id, acceptResult.Value.CreatedByUserId);
        Assert.Null(acceptResult.Value.PendingAdminUserId);
        Assert.All(
            _group.Members,
            member => Assert.Equal(GroupRole.Member, member.Role));
    }

    [Fact]
    public async Task CancelAndRejectTransfersClearPendingRecipient()
    {
        await _service.RequestAdministrationTransferAsync(
            _group.Id,
            new TransferGroupAdministrationRequest { TargetUserId = _member.Id });

        Assert.Null((await _service.CancelAdministrationTransferAsync(_group.Id)).Value.PendingAdminUserId);

        await _service.RequestAdministrationTransferAsync(
            _group.Id,
            new TransferGroupAdministrationRequest { TargetUserId = _member.Id });

        ActAs(_member);

        Assert.Null((await _service.RejectAdministrationTransferAsync(_group.Id)).Value.PendingAdminUserId);
        Assert.Equal(
            ErrorType.Conflict,
            (await _service.AcceptAdministrationTransferAsync(_group.Id)).FirstError.Type);
    }

    [Fact]
    public async Task MemberCanLeaveAndPendingTransferIsCancelled()
    {
        await _service.RequestAdministrationTransferAsync(
            _group.Id,
            new TransferGroupAdministrationRequest { TargetUserId = _member.Id });

        ActAs(_member);
        var result = await _service.RemoveMemberAsync(_group.Id, _member.Id);

        Assert.False(result.IsError);
        Assert.Single(_group.Members);
        Assert.Null(_group.PendingAdminUserId);
    }

    [Fact]
    public async Task AdminCannotLeave()
    {
        var result = await _service.RemoveMemberAsync(_group.Id, _admin.Id);

        Assert.Equal(ErrorType.Conflict, result.FirstError.Type);
    }

    [Fact]
    public async Task DeletionRequiresExactNameAndRemovesGroupSynchronously()
    {
        var invalidResult = await _service.DeleteAsync(
            _group.Id,
            new DeleteGroupRequest { ConfirmationName = _group.Name + " " });

        var deleteResult = await _service.DeleteAsync(
            _group.Id,
            new DeleteGroupRequest { ConfirmationName = _group.Name });

        Assert.Equal(ErrorType.Validation, invalidResult.FirstError.Type);
        Assert.Equal(GroupLifecycleStatus.Deleting, deleteResult.Value.Status);
        _groupRepository.Verify(repository => repository.Remove(_group), Times.Once);
    }

    [Fact]
    public async Task AnotherUsersGroupsAreForbidden()
    {
        var result = await _service.ListUserGroupsAsync(_member.Id);

        Assert.Equal(ErrorType.Forbidden, result.FirstError.Type);
        _groupRepository.Verify(
            repository => repository.ListMembershipsAsync(
                It.IsAny<Guid>(),
                It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Theory]
    [InlineData(0, 20)]
    [InlineData(1, 101)]
    [InlineData(1, 0)]
    [InlineData(int.MaxValue, 100)]
    public async Task PaginationRejectsInvalidBounds(int page, int pageSize)
    {
        var validator = new GetGroupsRequestValidator();
        var result = await validator.ValidateAsync(new GetGroupsRequest
        {
            Page = page,
            PageSize = pageSize
        });

        Assert.False(result.IsValid);
    }

    [Fact]
    public async Task ListUsesCurrentUserAndQueryPagination()
    {
        _groupRepository
            .Setup(repository => repository.ListAsync(
                _admin.Id,
                "term",
                2,
                10,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new GroupListResponse
            {
                Items = [],
                Page = 2,
                PageSize = 10,
                TotalCount = 0
            });

        var result = await _service.ListAsync(new GetGroupsRequest
        {
            Search = " term ",
            Page = 2,
            PageSize = 10
        });

        Assert.Equal(2, result.Value.Page);
        Assert.NotNull(typeof(GroupsController)
            .GetCustomAttributes(typeof(AuthorizeAttribute), false)
            .Single());
        Assert.IsType<FromQueryAttribute>(typeof(GroupsController)
            .GetMethod(nameof(GroupsController.GetGroups))!
            .GetParameters()[0]
            .GetCustomAttributes(typeof(FromQueryAttribute), false)
            .Single());
    }

    [Fact]
    public async Task ControllerReturnsCreatedLocation()
    {
        var controller = new GroupsController(_service);

        var createdResponse = await controller.CreateGroup(
            new CreateGroupRequest { Name = "Group" },
            default);

        var created = Assert.IsType<CreatedAtActionResult>(createdResponse.Result);
        Assert.Equal(nameof(GroupsController.GetGroupById), created.ActionName);
        Assert.Equal(201, created.StatusCode);
    }

    private void ActAs(User user) =>
        _currentUserProvider
            .Setup(provider => provider.GetAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync((ErrorOr<User>)user);

    private static User NewUser(string name) => User.Create(
        "https://issuer.test",
        name,
        name,
        name,
        email: null,
        emailVerified: false);
}
