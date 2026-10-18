using DiplomaGit.Application.Contracts.Notifications.Requests;
using DiplomaGit.Application.Contracts.Invitations.Requests;
using DiplomaGit.Application.Contracts.Notifications.Responses;
using DiplomaGit.Application.Contracts.Invitations.Responses;
using DiplomaGit.Application.Collaboration.Validation;
using DiplomaGit.Application.Collaboration;
using DiplomaGit.Application.Common.Interfaces;
using DiplomaGit.Application.Groups;
using DiplomaGit.Application.Users.Interfaces;
using DiplomaGit.Domain.Groups;
using DiplomaGit.Domain.Notifications;
using DiplomaGit.Domain.Users;
using ErrorOr;
using Moq;
using Xunit;

namespace DiplomaGit.UnitTests.Application.Groups;

public sealed class CollaborationServiceTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UnverifiedSenderCannotSendOrResendAndDoesNotTouchExistingPending(bool explicitResend)
    {
        // Arrange
        var invitation = GroupInvitation.Create(_group.Id, _admin.Id, _recipient.Email!, 3, DateTime.UtcNow);
        var expiry = invitation.ExpiresAtUtc;
        var updated = invitation.UpdatedAtUtc;
        _repository.Setup(x => x.GetPendingAsync(_group.Id, _recipient.NormalizedEmail!, It.IsAny<CancellationToken>()))
            .ReturnsAsync(invitation);
        _repository.Setup(x => x.GetInvitationAsync(invitation.Id, It.IsAny<CancellationToken>())).ReturnsAsync(invitation);
        _admin.SynchronizeIdentity("admin", _admin.Email, false);

        // Act
        var result = explicitResend
            ? await _service.ResendAsync(_group.Id, invitation.Id, new ResendInvitationRequest(10))
            : await _service.SendAsync(_group.Id, new SendInvitationRequest(_recipient.Email!, 10));

        // Assert
        Assert.Equal("User.EmailVerificationRequired", result.FirstError.Code);
        Assert.Equal(ErrorType.Forbidden, result.FirstError.Type);
        Assert.Equal(expiry, invitation.ExpiresAtUtc);
        Assert.Equal(updated, invitation.UpdatedAtUtc);
        Assert.Empty(_notifications);
        _repository.Verify(x => x.Add(It.IsAny<GroupInvitation>()), Times.Never);
        _groupRepository.Verify(x => x.GetAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<bool>(), It.IsAny<CancellationToken>()), Times.Never);

        _admin.SynchronizeIdentity("admin", _admin.Email, true);
        // Act
        var allowed = explicitResend
            ? await _service.ResendAsync(_group.Id, invitation.Id, new ResendInvitationRequest(10))
            : await _service.SendAsync(_group.Id, new SendInvitationRequest(_recipient.Email!, 10));
        // Assert
        Assert.False(allowed.IsError);
        Assert.Equal(10, invitation.Lifetime);
    }

    [Fact]
    public async Task LinkFailureIsReturnedInsteadOfASuccessfulInvitationResponse()
    {
        // Arrange
        _links.Setup(generator => generator.Create(It.IsAny<Guid>()))
            .Returns(InvitationErrors.InvalidLinkConfiguration);
        var request = new SendInvitationRequest("user@example.com", 3);

        // Act
        var result = await _service.SendAsync(_group.Id, request);

        // Assert
        Assert.True(result.IsError);
        Assert.Equal(InvitationErrors.InvalidLinkConfiguration.Code, result.FirstError.Code);
    }

    private readonly Mock<IGroupRepository> _groupRepository = new();
    private readonly Mock<IUserRepository> _userRepository = new();
    private readonly Mock<IInvitationRepository> _repository = new();
    private readonly Mock<INotificationRepository> _notificationRepository = new();
    private readonly Mock<IUnitOfWork> _transactions = new();
    private readonly Mock<ICurrentUserProvider> _current = new();
    private readonly Mock<IInvitationLinkGenerator> _links = new();
    private readonly List<Notification> _notifications = [];
    private readonly User _admin = User.Create("issuer", "admin", "admin", "Admin", "admin@example.com", true);
    private readonly User _recipient = User.Create("issuer", "user", "user", "User", "user@example.com", true);
    private readonly Group _group;
    private readonly CollaborationService _service;
    public CollaborationServiceTests()
    {
        _group = Group.Create("Group", _admin.Id);
        _links.Setup(x => x.Create(It.IsAny<Guid>())).Returns((Guid id) => (ErrorOr<string>)$"https://app.test/invitations/{id:D}");
        _service = new(_current.Object, _repository.Object, _groupRepository.Object, _userRepository.Object, _notificationRepository.Object, _transactions.Object, TimeProvider.System, _links.Object);
        ActAs(_admin);
        _transactions.Setup(value => value.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync((ErrorOr<Success>)Result.Success);
        _groupRepository.Setup(x => x.GetAsync(_group.Id, It.IsAny<Guid>(), true, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid groupId, Guid userId, bool tracked, CancellationToken _) => new GroupContext(userId, _group));
        _transactions.Setup(x => x.ExecuteAsync(It.IsAny<Func<Task<ErrorOr<InvitationResponse>>>>(), It.IsAny<CancellationToken>()))
            .Returns((Func<Task<ErrorOr<InvitationResponse>>> action, CancellationToken _) => action());
        _transactions.Setup(x => x.ExecuteAsync(It.IsAny<Func<Task<ErrorOr<NotificationResponse>>>>(), It.IsAny<CancellationToken>()))
            .Returns((Func<Task<ErrorOr<NotificationResponse>>> action, CancellationToken _) => action());
        _transactions.Setup(x => x.ExecuteAsync(It.IsAny<Func<Task<ErrorOr<IReadOnlyCollection<InvitationResponse>>>>>(), It.IsAny<CancellationToken>()))
            .Returns((Func<Task<ErrorOr<IReadOnlyCollection<InvitationResponse>>>> action, CancellationToken _) => action());
        _transactions.Setup(x => x.ExecuteAsync(It.IsAny<Func<Task<ErrorOr<NotificationListResponse>>>>(), It.IsAny<CancellationToken>()))
            .Returns((Func<Task<ErrorOr<NotificationListResponse>>> action, CancellationToken _) => action());
        _notificationRepository.Setup(x => x.GetNotificationAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid userId, string type, Guid referenceId, CancellationToken _) =>
                _notifications.SingleOrDefault(x => x.UserId == userId && x.Type == type && x.ReferenceId == referenceId));
        _notificationRepository.Setup(x => x.Add(It.IsAny<Notification>())).Callback((Notification notification) => _notifications.Add(notification));
        _notificationRepository.Setup(x => x.ListNotificationsAsync(It.IsAny<Guid>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid userId, int page, int size, CancellationToken _) =>
            {
                var items = _notifications.Where(x => x.UserId == userId).ToArray();
                return new NotificationListResponse(items.Select(CollaborationMapper.ToNotificationResponse).ToArray(), page, size, items.Length, items.Count(x => x.ReadAtUtc == null));
            });
        _userRepository.Setup(x => x.FindVerifiedUsersAsync("user@example.com", It.IsAny<CancellationToken>())).ReturnsAsync([_recipient]);
    }
    private void ActAsSequence(params User[] users)
    {
        var sequence = _current.SetupSequence(provider => provider.GetAsync(It.IsAny<CancellationToken>()));
        foreach (var user in users)
            sequence.ReturnsAsync((ErrorOr<User>)user);
    }
    private void ActAs(User user) => _current.Setup(x => x.GetAsync(It.IsAny<CancellationToken>())).ReturnsAsync((ErrorOr<User>)user);
    [Fact]
    public async Task MemberCannotSendButManagerCan()
    {
        // Arrange
        _group.AddMember(_admin.Id, _recipient.Id);
        ActAs(_recipient);

        _userRepository.Setup(x => x.FindVerifiedUsersAsync("other@example.com", It.IsAny<CancellationToken>())).ReturnsAsync([]);

        // Act
        var denied = await _service.SendAsync(_group.Id, new("other@example.com"));
        _group.ChangeMemberRole(_admin.Id, _recipient.Id, GroupRole.Manager);

        var allowed = await _service.SendAsync(_group.Id, new("other@example.com"));

        // Assert
        Assert.Equal(ErrorType.Forbidden, denied.FirstError.Type);
        Assert.False(allowed.IsError);
        Assert.Null(allowed.Value.RecipientUserId);
        _notificationRepository.Verify(x => x.Add(It.IsAny<Notification>()), Times.Never);
    }

    [Fact]
    public async Task RepeatedSendReusesInvitationAndCreatesRecipientNotification()
    {
        // Arrange
        var invitation = GroupInvitation.Create(_group.Id, _admin.Id, "user@example.com", 1, DateTime.UtcNow.AddHours(-1));
        _repository.Setup(x => x.GetPendingAsync(_group.Id, "user@example.com", It.IsAny<CancellationToken>())).ReturnsAsync(invitation);

        // Act
        var result = await _service.SendAsync(_group.Id, new(" USER@example.com "));

        // Assert
        Assert.Equal(invitation.Id, result.Value.Id);
        Assert.Equal(_recipient.Id, result.Value.RecipientUserId);
        Assert.Equal(3, result.Value.Lifetime);
        Assert.Single(_group.Members);
        _repository.Verify(x => x.Add(It.IsAny<GroupInvitation>()), Times.Never);
        _notificationRepository.Verify(x => x.Add(It.Is<Notification>(n => n.UserId == _recipient.Id && n.ReferenceId == invitation.Id)), Times.Once);
    }

    [Fact]
    public async Task UnverifiedOrForeignRecipientCannotAccept()
    {
        // Arrange
        var invitation = GroupInvitation.Create(_group.Id, _admin.Id, "user@example.com", 3, DateTime.UtcNow);
        _repository.Setup(x => x.GetInvitationAsync(invitation.Id, It.IsAny<CancellationToken>())).ReturnsAsync(invitation);

        var unverifiedUser = User.Create("issuer", "unverified", "u", "U", "user@example.com", false);
        ActAsSequence(_admin, unverifiedUser, _recipient);

        // Act
        var foreign = await _service.RespondAsync(invitation.Id, true);

        var unverified = await _service.RespondAsync(invitation.Id, true);
        var memberCountAfterRejectedAttempts = _group.Members.Count;

        var accepted = await _service.RespondAsync(invitation.Id, true);

        // Assert
        Assert.Equal(ErrorType.NotFound, foreign.FirstError.Type);
        Assert.Equal(ErrorType.NotFound, unverified.FirstError.Type);
        Assert.False(accepted.IsError);
        Assert.Equal(InvitationStatus.Accepted, accepted.Value.Status);
        Assert.Equal(GroupRole.Member, _group.Members.Single(x => x.UserId == _recipient.Id).Role);
        Assert.Equal(1, memberCountAfterRejectedAttempts);
    }

    [Fact]
    public async Task OtherGroupAndOtherUsersNotificationAreHidden()
    {
        // Arrange
        var invitation = GroupInvitation.Create(Guid.NewGuid(), _admin.Id, "user@example.com", 3, DateTime.UtcNow);
        _repository.Setup(x => x.GetInvitationAsync(invitation.Id, It.IsAny<CancellationToken>())).ReturnsAsync(invitation);

        // Act
        var cancelled = await _service.CancelAsync(_group.Id, invitation.Id);
        var id = Guid.NewGuid();
        var read = await _service.MarkReadAsync(id);

        // Assert
        Assert.Equal(ErrorType.NotFound, cancelled.FirstError.Type);
        Assert.Equal(ErrorType.NotFound, read.FirstError.Type);
        _notificationRepository.Verify(x => x.GetNotificationAsync(_admin.Id, id, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ConfirmedEmailBindsOldInvitationOnceAndAmbiguousEmailCannotClaimIt()
    {
        // Arrange
        var invitation = GroupInvitation.Create(_group.Id, _admin.Id, "user@example.com", 3, DateTime.UtcNow);
        ActAs(_recipient);

        var another = GroupInvitation.Create(_group.Id, _admin.Id, "user@example.com", 3, DateTime.UtcNow);
        var duplicateUser = User.Create("other-issuer", "other", "other", "Other", "user@example.com", true);
        _repository.SetupSequence(x => x.ListIncomingAsync(_recipient, It.IsAny<CancellationToken>()))
            .ReturnsAsync([invitation])
            .ReturnsAsync([invitation])
            .ReturnsAsync([another]);
        _userRepository.SetupSequence(x => x.FindVerifiedUsersAsync("user@example.com", It.IsAny<CancellationToken>()))
            .ReturnsAsync([_recipient])
            .ReturnsAsync([_recipient, duplicateUser]);

        // Act
        var first = await _service.ListIncomingAsync();
        var second = await _service.ListIncomingAsync();


        var ambiguous = await _service.ListIncomingAsync();

        // Assert
        Assert.Single(first.Value);
        Assert.Equal(_recipient.Id, invitation.RecipientUserId);
        Assert.Single(second.Value);
        _notificationRepository.Verify(x => x.Add(It.IsAny<Notification>()), Times.Once);
        Assert.Empty(ambiguous.Value);
        Assert.Null(another.RecipientUserId);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CreatorCannotInviteThemselvesEvenWithoutVerifiedEmail(bool verified)
    {
        // Arrange
        var creator = User.Create("issuer", "creator", "creator", "Creator", "test@mail.com", verified);
        var group = Group.Create("Group", creator.Id);
        ActAs(creator);
        _groupRepository.Setup(x => x.GetAsync(group.Id, It.IsAny<Guid>(), true, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid groupId, Guid userId, bool tracked, CancellationToken _) => new GroupContext(userId, group));

        // Act
        var result = await _service.SendAsync(group.Id, new(" TEST@MAIL.COM ", 3));

        // Assert
        Assert.Equal(verified ? "Invitations.AlreadyMember" : "User.EmailVerificationRequired", result.FirstError.Code);
        Assert.Equal(verified ? ErrorType.Conflict : ErrorType.Forbidden, result.FirstError.Type);
        _repository.Verify(x => x.Add(It.IsAny<GroupInvitation>()), Times.Never);
        _notificationRepository.Verify(x => x.Add(It.IsAny<Notification>()), Times.Never);
    }

    [Fact]
    public async Task UnverifiedMemberAddressAlsoPreventsSendingAndResending()
    {
        // Arrange
        var invitation = GroupInvitation.Create(_group.Id, _admin.Id, "unverified@mail.com", 3, DateTime.UtcNow);
        _groupRepository.Setup(x => x.HasMemberWithEmailAsync(_group.Id, invitation.NormalizedEmail, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _repository.Setup(x => x.GetInvitationAsync(invitation.Id, It.IsAny<CancellationToken>())).ReturnsAsync(invitation);

        // Act
        var sent = await _service.SendAsync(_group.Id, new("UNVERIFIED@mail.com"));
        var resent = await _service.ResendAsync(_group.Id, invitation.Id, new(7));

        // Assert
        Assert.Equal("Invitations.AlreadyMember", sent.FirstError.Code);
        Assert.Equal("Invitations.AlreadyMember", resent.FirstError.Code);
        _notificationRepository.Verify(x => x.Add(It.IsAny<Notification>()), Times.Never);
    }

    [Fact]
    public async Task NotificationListBindsVerifiedRecipientWithoutDuplicatingOrResettingReadState()
    {
        // Arrange
        var invitation = GroupInvitation.Create(_group.Id, _admin.Id, "user@example.com", 3, DateTime.UtcNow);
        _repository.Setup(x => x.ListIncomingAsync(_recipient, It.IsAny<CancellationToken>())).ReturnsAsync([invitation]);
        ActAs(_recipient);

        // Act
        var first = await _service.ListAsync(new GetNotificationsRequest { Page = 1, PageSize = 20 });
        _notifications.Single().MarkRead(DateTime.UtcNow);
        var second = await _service.ListAsync(new GetNotificationsRequest { Page = 1, PageSize = 20 });

        // Assert
        Assert.Single(first.Value.Items);
        Assert.Equal(invitation.Id, first.Value.Items.Single().ReferenceId);
        Assert.Equal(1, first.Value.UnreadCount);
        Assert.Single(second.Value.Items);
        Assert.Equal(0, second.Value.UnreadCount);
        Assert.NotNull(second.Value.Items.Single().ReadAtUtc);
        _notificationRepository.Verify(x => x.Add(It.IsAny<Notification>()), Times.Once);
    }

    [Fact]
    public async Task UnverifiedEmailCannotClaimInvitationNotifications()
    {
        // Arrange
        var user = User.Create("issuer", "unverified", "u", "U", "user@example.com", false);
        ActAs(user);

        // Act
        var result = await _service.ListAsync(new GetNotificationsRequest { Page = 1, PageSize = 20 });

        // Assert
        Assert.Empty(result.Value.Items);
        _repository.Verify(x => x.ListIncomingAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()), Times.Never);
        _notificationRepository.Verify(x => x.Add(It.IsAny<Notification>()), Times.Never);
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, true)]
    [InlineData(30, true)]
    [InlineData(null, true)]
    [InlineData(0, false)]
    [InlineData(31, false)]
    [InlineData(-1, false)]
    public async Task LifetimeValidatorsEnforceTheSameBounds(int? lifetime, bool valid)
    {
        // Arrange
        var sendValidator = new SendInvitationRequestValidator();
        var resendValidator = new ResendInvitationRequestValidator();
        var sendRequest = new SendInvitationRequest("user@example.com", lifetime);
        var resendRequest = new ResendInvitationRequest(lifetime);

        // Act
        var sendValidation = await sendValidator.ValidateAsync(sendRequest);
        var resendValidation = await resendValidator.ValidateAsync(resendRequest);

        // Assert
        Assert.Equal(valid, sendValidation.IsValid);
        Assert.Equal(valid, resendValidation.IsValid);
    }

    [Fact]
    public async Task InvitationLinkShowsOnlyItsVerifiedRecipientAndDoesNotJoinAutomatically()
    {
        // Arrange
        var invitation = GroupInvitation.Create(_group.Id, _admin.Id, "user@example.com", 3, DateTime.UtcNow);
        _repository.Setup(x => x.GetInvitationAsync(invitation.Id, It.IsAny<CancellationToken>())).ReturnsAsync(invitation);

        var unverifiedUser = User.Create("issuer", "unverified", "u", "U", "user@example.com", false);
        ActAsSequence(_admin, unverifiedUser, _recipient, _recipient);

        // Act
        var foreign = await _service.GetAsync(invitation.Id);

        var unverified = await _service.GetAsync(invitation.Id);

        var preview = await _service.GetAsync(invitation.Id);
        var again = await _service.GetAsync(invitation.Id);

        // Assert
        Assert.Equal(ErrorType.NotFound, foreign.FirstError.Type);
        Assert.Equal(ErrorType.NotFound, unverified.FirstError.Type);
        Assert.Equal($"https://app.test/invitations/{invitation.Id:D}", preview.Value.InvitationUrl);
        Assert.Equal(InvitationStatus.Pending, preview.Value.Status);
        Assert.Single(_group.Members);
        Assert.Single(_notifications);
        Assert.False(again.IsError);
        Assert.Single(_notifications);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task RespondingReadsTheInvitationWithoutCreatingAResultNotification(bool accept)
    {
        // Arrange
        var invitation = GroupInvitation.Create(_group.Id, _admin.Id, "user@example.com", 3, DateTime.UtcNow);
        invitation.Bind(_recipient.Id, _recipient.Email!);
        var notification = Notification.Create(_recipient.Id, "GroupInvitation", invitation.Id, "Приглашение в группу «Group»", DateTime.UtcNow);
        _notifications.Add(notification);
        _repository.Setup(x => x.GetInvitationAsync(invitation.Id, It.IsAny<CancellationToken>())).ReturnsAsync(invitation);
        ActAs(_recipient);

        // Act
        var response = await _service.RespondAsync(invitation.Id, accept);

        // Assert
        Assert.False(response.IsError);
        Assert.Equal(accept ? InvitationStatus.Accepted : InvitationStatus.Rejected, response.Value.Status);
        Assert.Single(_notifications);
        Assert.Equal("Приглашение в группу «Group»", notification.Title);
        Assert.NotNull(notification.ReadAtUtc);
        _notificationRepository.Verify(x => x.Add(It.IsAny<Notification>()), Times.Never);
    }

    [Fact]
    public async Task AcceptanceWithoutAnExistingNotificationDoesNotCreateOne()
    {
        // Arrange
        var invitation = GroupInvitation.Create(_group.Id, _admin.Id, "user@example.com", 3, DateTime.UtcNow);
        _repository.Setup(x => x.GetInvitationAsync(invitation.Id, It.IsAny<CancellationToken>())).ReturnsAsync(invitation);
        ActAs(_recipient);

        // Act
        var accepted = await _service.RespondAsync(invitation.Id, true);

        // Assert
        Assert.False(accepted.IsError);
        Assert.Empty(_notifications);
    }

    [Fact]
    public async Task CancellationReadsTheExistingInvitationWithoutANewAlert()
    {
        // Arrange
        var invitation = GroupInvitation.Create(_group.Id, _admin.Id, "user@example.com", 3, DateTime.UtcNow);
        invitation.Bind(_recipient.Id, _recipient.Email!);
        var notification = Notification.Create(_recipient.Id, "GroupInvitation", invitation.Id, "Invitation", DateTime.UtcNow);
        _notifications.Add(notification);
        _repository.Setup(x => x.GetInvitationAsync(invitation.Id, It.IsAny<CancellationToken>())).ReturnsAsync(invitation);

        // Act
        var cancelled = await _service.CancelAsync(_group.Id, invitation.Id);

        // Assert
        Assert.Equal(InvitationStatus.Cancelled, cancelled.Value.Status);
        Assert.NotNull(notification.ReadAtUtc);
        Assert.Equal("Invitation", notification.Title);
        Assert.Single(_notifications);
    }

    [Fact]
    public async Task ExpiredInvitationCannotBeAcceptedEvenBeforeTheDispatcherRuns()
    {
        // Arrange
        var invitation = GroupInvitation.Create(_group.Id, _admin.Id, "user@example.com", 1, DateTime.UtcNow.AddDays(-2));
        _repository.Setup(x => x.GetInvitationAsync(invitation.Id, It.IsAny<CancellationToken>())).ReturnsAsync(invitation);
        ActAs(_recipient);

        // Act
        var preview = await _service.GetAsync(invitation.Id);
        var accepted = await _service.RespondAsync(invitation.Id, true);

        // Assert
        Assert.Equal(InvitationStatus.Expired, preview.Value.Status);
        Assert.Equal(ErrorType.Conflict, accepted.FirstError.Type);
        Assert.Single(_group.Members);
        Assert.Empty(_notifications);
    }
}
