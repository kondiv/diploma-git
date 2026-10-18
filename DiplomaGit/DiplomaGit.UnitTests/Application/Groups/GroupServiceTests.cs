using DiplomaGit.Application.Common.Interfaces;
using DiplomaGit.Application.Contracts.Groups.Requests;
using DiplomaGit.Application.Contracts.Groups.Responses;
using DiplomaGit.Application.Groups;
using DiplomaGit.Application.Groups.Validation;
using DiplomaGit.Application.Users.Interfaces;
using DiplomaGit.Application.Users.Models;
using DiplomaGit.Application.Users.Mappings;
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
    [Fact]
    public async Task UnverifiedUserCannotCreateGroupAndNewVerifiedProfileAllowsCreation()
    {
        // Arrange
        _admin.SynchronizeIdentity("admin", "admin@example.com", false);
        // Act
        var denied = await _service.CreateAsync(new CreateGroupRequest { Name = "Denied" });
        // Assert
        Assert.Equal("User.EmailVerificationRequired", denied.FirstError.Code);
        Assert.Equal(ErrorType.Forbidden, denied.FirstError.Type);
        _groupRepository.Verify(x => x.Add(It.IsAny<Group>()), Times.Never);
        _unitOfWork.Verify(x => x.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);

        _admin.SynchronizeIdentity("admin", "admin@example.com", true);
        // Act
        var allowed = await _service.CreateAsync(new CreateGroupRequest { Name = "Allowed" });
        // Assert
        Assert.False(allowed.IsError);
        _groupRepository.Verify(x => x.Add(It.IsAny<Group>()), Times.Once);
    }

    private readonly User _admin = NewUser("admin");
    private readonly User _member = NewUser("member");
    private readonly Mock<ICurrentUserProvider> _currentUserProvider = new();
    private readonly Mock<IGroupRepository> _groupRepository = new();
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

        _groupRepository.Setup(repository => repository.GetMemberProfilesAsync(
                It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => new Dictionary<Guid, PublicUserProfile>
            {
                [_admin.Id] = UserMapper.ToPublicProfile(_admin),
                [_member.Id] = UserMapper.ToPublicProfile(_member)
            });

        _unitOfWork
            .Setup(unitOfWork => unitOfWork.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync((ErrorOr<Success>)Result.Success);

        _service = new GroupService(
            _currentUserProvider.Object,
            _groupRepository.Object,
            _unitOfWork.Object);
    }

    [Fact]
    public async Task MemberSeesOtherMembersAvatarAndItsReplacementOrRemovalWithoutLeakingStorageKey()
    {
        // Arrange
        ActAs(_member);
        _admin.SetAvatar("users/admin/avatars/first.png");
        // Act
        var first = await _service.GetAsync(_group.Id);
        _admin.SetAvatar("users/admin/avatars/second.png");
        var second = await _service.GetAsync(_group.Id);
        _admin.RemoveAvatar();
        var removed = await _service.GetAsync(_group.Id);
        // Assert
        Assert.False(first.IsError);
        var firstAvatar = first.Value.Members.Single(x => x.UserId == _admin.Id).AvatarUrl;
        var secondAvatar = second.Value.Members.Single(x => x.UserId == _admin.Id).AvatarUrl;
        Assert.StartsWith($"/api/v1/users/{_admin.Id:D}/avatar?v=", firstAvatar);
        Assert.EndsWith("&cache=2", firstAvatar);
        Assert.DoesNotContain("first.png", firstAvatar);
        Assert.NotEqual(firstAvatar, secondAvatar);
        Assert.Null(removed.Value.Members.Single(x => x.UserId == _admin.Id).AvatarUrl);
        Assert.Null(first.Value.Members.Single(x => x.UserId == _member.Id).AvatarUrl);
        _groupRepository.Verify(x => x.GetMemberProfilesAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()), Times.Exactly(3));
        _groupRepository.Verify(x => x.GetMemberNamesAsync(It.IsAny<IReadOnlyCollection<Guid>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CreateAssignsCreatorAsAdminAndMember()
    {
        // Arrange
        Group? addedGroup = null;
        _groupRepository
            .Setup(repository => repository.Add(It.IsAny<Group>()))
            .Callback<Group>(group => addedGroup = group);

        // Act
        var result = await _service.CreateAsync(new CreateGroupRequest
        {
            Name = "  My group  "
        });

        // Assert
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
        // Arrange
        var validator = new CreateGroupRequestValidator();

        // Act
        var result = await validator.ValidateAsync(new CreateGroupRequest
        {
            Name = name!
        });

        // Assert
        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, failure => failure.ErrorCode == "Groups.Name");
        _groupRepository.Verify(
            repository => repository.Add(It.IsAny<Group>()),
            Times.Never);
    }

    [Fact]
    public async Task UnauthenticatedRequestDoesNotAccessGroups()
    {
        // Arrange
        _currentUserProvider
            .Setup(provider => provider.GetAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync((ErrorOr<User>)Error.Unauthorized());

        // Act
        var result = await _service.GetAsync(_group.Id);

        // Assert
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
        // Arrange
        ActAs(NewUser("outsider"));

        // Act
        var groupResult = await _service.GetAsync(_group.Id);
        var memberResult = await _service.GetMemberAsync(_group.Id, _member.Id);

        // Assert
        Assert.Equal(ErrorType.NotFound, groupResult.FirstError.Type);
        Assert.Equal(ErrorType.NotFound, memberResult.FirstError.Type);
    }

    [Fact]
    public async Task DetailsReturnDisplayNames()
    {
        // Arrange
        // Inputs are provided by the test parameters or the shared fixture.

        // Act
        var result = await _service.GetAsync(_group.Id);

        // Assert
        Assert.Equal(
            _member.DisplayName,
            result.Value.Members.Single(member => member.UserId == _member.Id).Name);
    }

    [Fact]
    public async Task GetMemberReturnsNotFoundForUserOutsideGroup()
    {
        // Arrange
        // Inputs are provided by the test parameters or the shared fixture.

        // Act
        var result = await _service.GetMemberAsync(_group.Id, Guid.NewGuid());

        // Assert
        Assert.Equal(ErrorType.NotFound, result.FirstError.Type);
        Assert.Equal("Groups.MemberNotFound", result.FirstError.Code);
    }

    [Fact]
    public async Task MemberCannotRenameOrChangeRoles()
    {
        // Arrange
        ActAs(_member);

        // Act
        var renameResult = await _service.RenameAsync(
            _group.Id,
            new RenameGroupRequest { Name = "new" });
        var roleResult = await _service.ChangeRoleAsync(
            _group.Id,
            _admin.Id,
            new ChangeGroupMemberRoleRequest { Role = GroupRole.Member });

        // Assert
        Assert.Equal(ErrorType.Forbidden, renameResult.FirstError.Type);
        Assert.Equal(ErrorType.Forbidden, roleResult.FirstError.Type);
        Assert.Equal("Test group", _group.Name);
    }

    [Fact]
    public async Task AdminCanRenameAndChangeVisibility()
    {
        // Arrange
        // Inputs are provided by the test parameters or the shared fixture.

        // Act
        var renameResult = await _service.RenameAsync(
            _group.Id,
            new RenameGroupRequest { Name = "Renamed" });
        var visibilityResult = await _service.UpdateSettingsAsync(
            _group.Id,
            new UpdateGroupSettingsRequest
            {
                MembersCanViewDocuments = true
            });

        // Assert
        Assert.Equal("Renamed", renameResult.Value.Name);
        Assert.True(visibilityResult.Value.MembersCanViewDocuments);
    }

    [Fact]
    public async Task RoleChangeRejectsUnknownRoleAndMissingMember()
    {
        // Arrange
        var validator = new ChangeGroupMemberRoleRequestValidator();

        // Act
        var invalidRoleResult = await validator.ValidateAsync(
            new ChangeGroupMemberRoleRequest { Role = (GroupRole)999 });
        var missingMemberResult = await _service.ChangeRoleAsync(
            _group.Id,
            Guid.NewGuid(),
            new ChangeGroupMemberRoleRequest { Role = GroupRole.Member });

        // Assert
        Assert.False(invalidRoleResult.IsValid);
        Assert.Contains(
            invalidRoleResult.Errors,
            failure => failure.ErrorCode == "Groups.Role");
        Assert.Equal(ErrorType.NotFound, missingMemberResult.FirstError.Type);
    }

    [Fact]
    public async Task ManagerCannotDemoteSelfOrDeleteGroup()
    {
        // Arrange
        _group.ChangeMemberRole(_admin.Id, _member.Id, GroupRole.Manager);
        ActAs(_member);

        // Act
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

        // Assert
        Assert.Equal(ErrorType.Conflict, roleResult.FirstError.Type);
        Assert.Equal(ErrorType.Forbidden, deleteResult.FirstError.Type);
        Assert.Equal(ErrorType.Conflict, leaveResult.FirstError.Type);
    }

    [Fact]
    public async Task AcceptTransferRequiresRecipientAndResetsRoles()
    {
        // Arrange
        _group.ChangeMemberRole(_admin.Id, _member.Id, GroupRole.Manager);

        ActAsSequence(_admin, _admin, _member);

        // Act
        var requestResult = await _service.RequestAdministrationTransferAsync(
            _group.Id,
            new TransferGroupAdministrationRequest { TargetUserId = _member.Id });
        var wrongRecipientResult = await _service.AcceptAdministrationTransferAsync(_group.Id);

        var acceptResult = await _service.AcceptAdministrationTransferAsync(_group.Id);

        // Assert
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
        // Arrange
        // Inputs are provided by the test parameters or the shared fixture.

        ActAsSequence(_admin, _admin, _admin, _member, _member);

        // Act
        await _service.RequestAdministrationTransferAsync(
            _group.Id,
            new TransferGroupAdministrationRequest { TargetUserId = _member.Id });
        var cancelled = await _service.CancelAdministrationTransferAsync(_group.Id);
        await _service.RequestAdministrationTransferAsync(
            _group.Id,
            new TransferGroupAdministrationRequest { TargetUserId = _member.Id });

        var rejected = await _service.RejectAdministrationTransferAsync(_group.Id);
        var accepted = await _service.AcceptAdministrationTransferAsync(_group.Id);

        // Assert
        Assert.Null(cancelled.Value.PendingAdminUserId);
        Assert.Null(rejected.Value.PendingAdminUserId);
        Assert.Equal(ErrorType.Conflict, accepted.FirstError.Type);
    }

    [Fact]
    public async Task MemberCanLeaveAndPendingTransferIsCancelled()
    {
        // Arrange
        ActAsSequence(_admin, _member);
        await _service.RequestAdministrationTransferAsync(
            _group.Id,
            new TransferGroupAdministrationRequest { TargetUserId = _member.Id });


        // Act
        var result = await _service.RemoveMemberAsync(_group.Id, _member.Id);

        // Assert
        Assert.False(result.IsError);
        Assert.Single(_group.Members);
        Assert.Null(_group.PendingAdminUserId);
    }

    [Fact]
    public async Task AdminCannotLeave()
    {
        // Arrange
        // Inputs are provided by the test parameters or the shared fixture.

        // Act
        var result = await _service.RemoveMemberAsync(_group.Id, _admin.Id);

        // Assert
        Assert.Equal(ErrorType.Conflict, result.FirstError.Type);
    }
    
    [Fact]
    public async Task AnotherUsersGroupsAreForbidden()
    {
        // Arrange
        // Inputs are provided by the test parameters or the shared fixture.

        // Act
        var result = await _service.ListUserGroupsAsync(_member.Id);

        // Assert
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
        // Arrange
        var validator = new GetGroupsRequestValidator();

        // Act
        var result = await validator.ValidateAsync(new GetGroupsRequest
        {
            Page = page,
            PageSize = pageSize
        });

        // Assert
        Assert.False(result.IsValid);
    }

    [Fact]
    public async Task ListUsesCurrentUserAndQueryPagination()
    {
        // Arrange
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

        // Act
        var result = await _service.ListAsync(new GetGroupsRequest
        {
            Search = " term ",
            Page = 2,
            PageSize = 10
        });

        // Assert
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
        // Arrange
        var controller = new GroupsController(_service);

        // Act
        var createdResponse = await controller.CreateGroup(
            new CreateGroupRequest { Name = "Group" },
            default);

        // Assert
        var created = Assert.IsType<CreatedAtActionResult>(createdResponse.Result);
        Assert.Equal(nameof(GroupsController.GetGroupById), created.ActionName);
        Assert.Equal(201, created.StatusCode);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ManagerCanUpdateSettingsInOneSave(bool value)
    {
        // Arrange
        _group.SetMemberDocumentVisibility(_admin.Id, !value);
        _group.ChangeMemberRole(_admin.Id, _member.Id, GroupRole.Manager);
        ActAs(_member);

        // Act
        var result = await _service.UpdateSettingsAsync(_group.Id,
            new UpdateGroupSettingsRequest { MembersCanViewDocuments = value });

        // Assert
        Assert.False(result.IsError);
        Assert.Equal(value, result.Value.MembersCanViewDocuments);
        Assert.Equal(value, _group.MembersCanViewDocuments);
        _unitOfWork.Verify(work => work.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData(GroupRole.Member)]
    [InlineData(GroupRole.Reviewer)]
    public async Task OrdinaryMembersCannotUpdateSettings(GroupRole role)
    {
        // Arrange
        _group.ChangeMemberRole(_admin.Id, _member.Id, role);
        ActAs(_member);

        // Act
        var result = await _service.UpdateSettingsAsync(_group.Id,
            new UpdateGroupSettingsRequest { MembersCanViewDocuments = true });

        // Assert
        Assert.Equal(ErrorType.Forbidden, result.FirstError.Type);
        Assert.False(_group.MembersCanViewDocuments);
        _unitOfWork.Verify(work => work.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task OutsiderCannotUpdateSettings()
    {
        // Arrange
        ActAs(NewUser("outsider"));

        // Act
        var result = await _service.UpdateSettingsAsync(_group.Id,
            new UpdateGroupSettingsRequest { MembersCanViewDocuments = true });

        // Assert
        Assert.Equal(ErrorType.NotFound, result.FirstError.Type);
        Assert.False(_group.MembersCanViewDocuments);
        _unitOfWork.Verify(work => work.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task DeletingGroupRejectsSettingsUpdate()
    {
        // Arrange
        _group.BeginDeletion(_admin.Id, _group.Name);

        // Act
        var result = await _service.UpdateSettingsAsync(_group.Id,
            new UpdateGroupSettingsRequest { MembersCanViewDocuments = true });

        // Assert
        Assert.Equal(ErrorType.Conflict, result.FirstError.Type);
        Assert.False(_group.MembersCanViewDocuments);
        _unitOfWork.Verify(work => work.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task OmittedAndUnchangedSettingsPreserveTimestamp()
    {
        // Arrange
        var updatedAt = _group.UpdatedAtUtc;

        // Act
        var omittedResult = await _service.UpdateSettingsAsync(_group.Id, new UpdateGroupSettingsRequest());
        var unchangedResult = await _service.UpdateSettingsAsync(_group.Id,
            new UpdateGroupSettingsRequest { MembersCanViewDocuments = false });

        // Assert
        Assert.False(omittedResult.IsError);
        Assert.False(unchangedResult.IsError);
        Assert.False(_group.MembersCanViewDocuments);
        Assert.Equal(updatedAt, _group.UpdatedAtUtc);
    }

    private void ActAsSequence(params User[] users)
    {
        var sequence = _currentUserProvider.SetupSequence(provider => provider.GetAsync(It.IsAny<CancellationToken>()));
        foreach (var user in users)
            sequence.ReturnsAsync((ErrorOr<User>)user);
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
        email: $"{name}@example.com",
        emailVerified: true);
}
