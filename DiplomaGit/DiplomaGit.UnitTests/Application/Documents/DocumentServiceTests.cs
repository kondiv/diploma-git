using DiplomaGit.Application.Common.Interfaces;
using DiplomaGit.Application.Contracts.Documents.Requests;
using DiplomaGit.Application.Contracts.Documents.Responses;
using DiplomaGit.Application.Documents;
using DiplomaGit.Application.Groups;
using DiplomaGit.Application.Users.Interfaces;
using DiplomaGit.Domain.Documents;
using DiplomaGit.Domain.Groups;
using DiplomaGit.Domain.Users;
using ErrorOr;
using Moq;
using System.Text.Json;
using Xunit;

namespace DiplomaGit.UnitTests.Application.Documents;

public sealed class DocumentServiceTests
{
    private readonly User _owner = NewUser("owner");
    private readonly User _recipient = NewUser("recipient");
    private readonly Mock<ICurrentUserProvider> _currentUserProvider = new();
    private readonly Mock<IDocumentRepository> _documentRepository = new();
    private readonly Mock<IGroupRepository> _groupRepository = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();
    private readonly DocumentService _service;

    public DocumentServiceTests()
    {
        ActAs(_owner);
        _unitOfWork
            .Setup(unitOfWork => unitOfWork.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync((ErrorOr<Success>)Result.Success);

        _service = new DocumentService(
            _currentUserProvider.Object,
            _documentRepository.Object,
            _groupRepository.Object,
            _unitOfWork.Object);
    }

    [Fact]
    public async Task CreateAllowsDocumentWithoutStyle()
    {
        Document? addedDocument = null;
        _documentRepository
            .Setup(repository => repository.Add(It.IsAny<Document>()))
            .Callback<Document>(document => addedDocument = document);

        var result = await _service.CreateAsync(new CreateDocumentRequest
        {
            Title = "  Дипломная работа  ",
            StyleId = null
        });

        Assert.False(result.IsError);
        Assert.Equal("Дипломная работа", result.Value.Title);
        Assert.NotNull(addedDocument);
        Assert.Equal("{}", addedDocument.ContentJson);
    }

    [Fact]
    public async Task GroupMemberCanCreateDocumentForSelectedGroup()
    {
        var group = Group.Create("Кафедра", _owner.Id);
        Document? addedDocument = null;
        SetupGroup(group, _owner);
        _documentRepository
            .Setup(repository => repository.Add(It.IsAny<Document>()))
            .Callback<Document>(document => addedDocument = document);

        var result = await _service.CreateForGroupAsync(
            group.Id,
            new CreateDocumentRequest { Title = "Групповой документ", StyleId = null });

        Assert.False(result.IsError);
        Assert.Equal(group.Id, addedDocument?.GroupId);
    }

    [Fact]
    public async Task GroupDocumentListOnlyReturnsDocumentsVisibleToMember()
    {
        var group = Group.Create("Кафедра", _owner.Id);
        group.AddMember(_owner.Id, _recipient.Id);
        var ownerDocument = Document.CreateGroupDraft("Чужой", group.Id, _owner.Id, null);
        var recipientDocument = Document.CreateGroupDraft("Свой", group.Id, _recipient.Id, null);

        SetupGroup(group, _recipient);
        _documentRepository
            .Setup(repository => repository.ListByGroupAsync(group.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync([ownerDocument, recipientDocument]);
        ActAs(_recipient);

        var result = await _service.ListForGroupAsync(group.Id);

        Assert.False(result.IsError);
        Assert.Single(result.Value);
        Assert.Equal(recipientDocument.Id, result.Value.Single().Id);
    }

    [Fact]
    public async Task EditPermissionAllowsUpdatingPersonalDocument()
    {
        var document = Document.CreateDraft("Работа", _owner.Id, null);
        SetupDocument(document, trackChanges: true);
        _documentRepository
            .Setup(repository => repository.HasUserAccessAsync(
                document.Id, _recipient.Id, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        _documentRepository
            .Setup(repository => repository.HasUserAccessAsync(
                document.Id, _recipient.Id, DocumentAccessLevel.Edit, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        ActAs(_recipient);

        var result = await _service.UpdateAsync(document.Id, new UpdateDocumentRequest
        {
            Title = "Новая версия",
            StyleId = null,
            Content = JsonSerializer.SerializeToElement(new { text = "Содержимое" })
        });

        Assert.False(result.IsError);
        Assert.Equal("Новая версия", document.Title);
    }

    [Fact]
    public async Task OwnerCanCreateAndAnotherUserCanClaimCommentLink()
    {
        var document = Document.CreateDraft("Работа", _owner.Id, null);
        DocumentShareLink? addedLink = null;
        DocumentUserAccess? addedAccess = null;

        SetupDocument(document, trackChanges: false);
        _documentRepository
            .Setup(repository => repository.AddShareLink(It.IsAny<DocumentShareLink>()))
            .Callback<DocumentShareLink>(link => addedLink = link);

        var created = await _service.CreateShareLinkAsync(
            document.Id,
            new CreateDocumentShareLinkRequest { Permission = DocumentAccessLevel.Comment });

        Assert.False(created.IsError);
        Assert.NotNull(addedLink);
        Assert.NotEqual(created.Value.Token, addedLink.TokenHash);

        ActAs(_recipient);
        _documentRepository
            .Setup(repository => repository.GetShareLinkByTokenHashAsync(
                addedLink.TokenHash, true, It.IsAny<CancellationToken>()))
            .ReturnsAsync(addedLink);
        _documentRepository
            .Setup(repository => repository.GetUserAccessAsync(
                document.Id, _recipient.Id, true, It.IsAny<CancellationToken>()))
            .ReturnsAsync((DocumentUserAccess?)null);
        _documentRepository
            .Setup(repository => repository.AddUserAccess(It.IsAny<DocumentUserAccess>()))
            .Callback<DocumentUserAccess>(access => addedAccess = access);

        var claimed = await _service.ClaimShareLinkAsync(created.Value.Token);

        Assert.False(claimed.IsError);
        Assert.True(addedLink.IsClaimed);
        Assert.Equal(_recipient.Id, addedLink.ClaimedByUserId);
        Assert.NotNull(addedAccess);
        Assert.True(addedAccess.CanView);
        Assert.True(addedAccess.CanComment);
        Assert.False(addedAccess.CanEdit);
    }

    [Fact]
    public async Task ShareLinkCannotBeUsedTwice()
    {
        var link = DocumentShareLink.Create(
            Guid.CreateVersion7(),
            _owner.Id,
            "HASH",
            DocumentAccessLevel.View,
            DateTime.UtcNow.AddDays(1));
        link.Claim(_recipient.Id);

        _documentRepository
            .Setup(repository => repository.GetShareLinkByTokenHashAsync(
                It.IsAny<string>(), true, It.IsAny<CancellationToken>()))
            .ReturnsAsync(link);
        ActAs(NewUser("second"));

        var result = await _service.ClaimShareLinkAsync("token");

        Assert.Equal(ErrorType.NotFound, result.FirstError.Type);
    }

    [Fact]
    public async Task OwnerCanDeletePersonalDocument()
    {
        var document = Document.CreateDraft("Работа", _owner.Id, null);
        SetupDocument(document, trackChanges: true);

        var result = await _service.DeleteAsync(document.Id);

        Assert.False(result.IsError);
        _documentRepository.Verify(repository => repository.Remove(document), Times.Once);
    }

    [Fact]
    public async Task GroupManagerCanDeleteGroupDocument()
    {
        var group = Group.Create("Кафедра", _owner.Id);
        var document = Document.CreateGroupDraft("Работа", group.Id, _recipient.Id, null);
        SetupDocument(document, trackChanges: true);
        SetupGroup(group, _owner);

        var result = await _service.DeleteAsync(document.Id);

        Assert.False(result.IsError);
        _documentRepository.Verify(repository => repository.Remove(document), Times.Once);
    }

    [Fact]
    public async Task GroupMemberCanDeleteOwnDocumentThroughGroupRoute()
    {
        var group = Group.Create("Кафедра", _owner.Id);
        group.AddMember(_owner.Id, _recipient.Id);
        var document = Document.CreateGroupDraft("Работа", group.Id, _recipient.Id, null);
        SetupDocument(document, trackChanges: true);
        SetupGroup(group, _recipient);
        ActAs(_recipient);

        var result = await _service.DeleteForGroupAsync(group.Id, document.Id);

        Assert.False(result.IsError);
        _documentRepository.Verify(repository => repository.Remove(document), Times.Once);
    }

    [Fact]
    public async Task GroupMemberCannotDeleteAnotherUsersDocument()
    {
        var group = Group.Create("Кафедра", _owner.Id);
        group.AddMember(_owner.Id, _recipient.Id);
        var document = Document.CreateGroupDraft("Работа", group.Id, _owner.Id, null);
        SetupDocument(document, trackChanges: true);
        SetupGroup(group, _recipient);
        ActAs(_recipient);

        var result = await _service.DeleteForGroupAsync(group.Id, document.Id);

        Assert.Equal(ErrorType.Forbidden, result.FirstError.Type);
        _documentRepository.Verify(repository => repository.Remove(document), Times.Never);
    }

    [Fact]
    public async Task PersonalShareLinksAreRejectedForGroupDocuments()
    {
        var document = Document.CreateGroupDraft(
            "Групповой документ",
            Guid.CreateVersion7(),
            _owner.Id,
            null);
        SetupDocument(document, trackChanges: false);

        var result = await _service.CreateShareLinkAsync(
            document.Id,
            new CreateDocumentShareLinkRequest { Permission = DocumentAccessLevel.View });

        Assert.Equal(ErrorType.Validation, result.FirstError.Type);
        _documentRepository.Verify(
            repository => repository.AddShareLink(It.IsAny<DocumentShareLink>()),
            Times.Never);
    }

    private void SetupDocument(Document document, bool trackChanges) =>
        _documentRepository
            .Setup(repository => repository.GetAsync(
                document.Id,
                trackChanges,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(document);

    private void SetupGroup(Group group, User currentUser) =>
        _groupRepository
            .Setup(repository => repository.GetAsync(
                group.Id,
                currentUser.Id,
                false,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(new GroupContext(currentUser.Id, group));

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

