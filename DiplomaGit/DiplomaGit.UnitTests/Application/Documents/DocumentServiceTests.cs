// Проверяет сценарии документов, сохранение файлов и ограничения доступа.
using DiplomaGit.Application.Common.Interfaces;
using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Application.Contracts.Documents.Requests;
using DiplomaGit.Application.Contracts.Documents.Responses;
using DiplomaGit.Application.Documents;
using DiplomaGit.Application.Groups;
using DiplomaGit.Application.Users.Interfaces;
using DiplomaGit.Domain.Documents;
using DiplomaGit.Domain.Groups;
using DiplomaGit.Domain.Users;
using DiplomaGit.Infrastructure.Documents;
using ErrorOr;
using Moq;
using Xunit;

namespace DiplomaGit.UnitTests.Application.Documents;

public sealed class DocumentServiceTests
{
    private readonly User _owner = NewUser("owner");
    private readonly User _recipient = NewUser("recipient");
    private readonly Mock<ICurrentUserProvider> _currentUserProvider = new();
    private readonly Mock<IDocumentRepository> _documentRepository = new();
    private readonly Mock<IDocumentTemplateRepository> _templates = new();
    private readonly Mock<IGroupRepository> _groupRepository = new();
    private readonly Mock<IDocumentFileStorage> _documentFileStorage = new();
    private readonly Mock<IDocumentContentCodec> _documentContentCodec = new();
    private readonly Mock<IUnitOfWork> _unitOfWork = new();
    private readonly DocumentService _service;

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ImportUsesSelectedStyleWithoutCreatingAnotherStyle(bool system)
    {
        var style = system
            ? DocumentStyle.CreateSystem("Системный", DocumentStyleDefinition.Gost7322017())
            : DocumentStyle.CreatePersonal("Личный", _owner.Id, DocumentStyleDefinition.Gost7322017());
        var imported = new ImportedDocument([4, 5, 6]);
        var formatted = imported with { Content = [7, 8, 9] };

        _documentRepository.Setup(repository => repository.GetStyleAsync(style.Id, false, It.IsAny<CancellationToken>()))
            .ReturnsAsync(style);
        _documentContentCodec.Setup(codec => codec.Import(It.IsAny<byte[]>()))
            .Returns(imported);
        _documentContentCodec.Setup(codec => codec.ApplyImportedStyle(imported, It.IsAny<DocumentStyleDefinition>()))
            .Returns(formatted);

        var result = await _service.ImportPersonalAsync("Документ.docx", [1, 2, 3], styleId: style.Id);

        Assert.False(result.IsError);
        Assert.Equal(style.Id, result.Value.StyleId);
        _documentRepository.Verify(repository => repository.AddStyle(It.IsAny<DocumentStyle>()), Times.Never);
        _documentFileStorage.Verify(storage => storage.UploadAsync(
            It.IsAny<string>(), formatted.Content, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData("foreign")]
    [InlineData("group")]
    [InlineData("missing")]
    public async Task ImportRejectsUnavailableStyleBeforeReadingOrSavingFile(string scope)
    {
        var style = scope == "group"
            ? DocumentStyle.CreateForGroup("Групповой", Guid.CreateVersion7(), _owner.Id, DocumentStyleDefinition.Gost7322017())
            : DocumentStyle.CreatePersonal("Чужой", _recipient.Id, DocumentStyleDefinition.Gost7322017());
        _documentRepository.Setup(repository => repository.GetStyleAsync(style.Id, false, It.IsAny<CancellationToken>()))
            .ReturnsAsync(scope == "missing" ? null : style);

        var result = await _service.ImportPersonalAsync("Документ.docx", [1, 2, 3], styleId: style.Id);

        Assert.True(result.IsError);
        Assert.Equal(DocumentErrors.StyleNotFound, result.FirstError);
        _documentContentCodec.VerifyNoOtherCalls();
        _documentFileStorage.VerifyNoOtherCalls();
        _documentRepository.Verify(repository => repository.AddStyle(It.IsAny<DocumentStyle>()), Times.Never);
        _unitOfWork.Verify(work => work.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ImportDoesNotSaveWhenSelectedStyleCannotBeApplied()
    {
        var style = DocumentStyle.CreatePersonal("Личный", _owner.Id, DocumentStyleDefinition.Gost7322017());
        _documentRepository.Setup(repository => repository.GetStyleAsync(style.Id, false, It.IsAny<CancellationToken>()))
            .ReturnsAsync(style);
        _documentContentCodec.Setup(codec => codec.Import(It.IsAny<byte[]>()))
            .Returns(new ImportedDocument([4, 5, 6]));
        _documentContentCodec.Setup(codec => codec.ApplyImportedStyle(It.IsAny<ImportedDocument>(), It.IsAny<DocumentStyleDefinition>()))
            .Returns(DocumentErrors.UnsupportedImportedEdit);

        var result = await _service.ImportPersonalAsync("Документ.docx", [1, 2, 3], styleId: style.Id);

        Assert.Equal(DocumentErrors.UnsupportedImportedEdit, result.FirstError);
        _documentFileStorage.VerifyNoOtherCalls();
        _unitOfWork.Verify(work => work.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ImportCreatesOnlyPersonalDocumentAndStoresPreparedPackage()
    {
        // Arrange
        Document? created = null;
        byte[] source = [1, 2, 3];
        byte[] prepared = [4, 5, 6];
        _documentContentCodec.Setup(codec => codec.Import(source))
            .Returns((ErrorOr<ImportedDocument>)new ImportedDocument(prepared));
        _documentRepository.Setup(repository => repository.Add(It.IsAny<Document>()))
            .Callback<Document>(document => created = document);

        // Act
        var result = await _service.ImportPersonalAsync("Личная работа.docx", source);

        // Assert
        Assert.False(result.IsError);
        Assert.NotNull(created);
        Assert.Null(created.GroupId);
        Assert.NotNull(created.StyleId);
        _documentRepository.Verify(repository => repository.AddStyle(It.Is<DocumentStyle>(style => style.Id == created.StyleId
            && style.CreatedByUserId == _owner.Id && style.GroupId == null && style.Name.StartsWith("Личная работа_"))), Times.Once);
        Assert.Equal(_owner.Id, created.CreatedByUserId);
        Assert.Equal("Личная работа", created.Title);
        Assert.Contains("/imported/", created.StorageKey);
        _documentFileStorage.Verify(storage => storage.UploadAsync(created.StorageKey!, prepared, It.IsAny<CancellationToken>()), Times.Once);
        _groupRepository.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task FailedImportSaveRemovesUploadedFileAndTrackedDocument()
    {
        // Arrange
        _documentContentCodec.Setup(codec => codec.Import(It.IsAny<byte[]>()))
            .Returns((ErrorOr<ImportedDocument>)new ImportedDocument([4, 5, 6]));
        _unitOfWork.Setup(work => work.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync((ErrorOr<Success>)Error.Failure("Test.Save", "Failure"));

        // Act
        var result = await _service.ImportPersonalAsync("Личная работа.docx", [1, 2, 3]);

        // Assert
        Assert.True(result.IsError);
        _unitOfWork.Verify(work => work.ClearTrackedChanges(), Times.Once);
        _documentFileStorage.Verify(storage => storage.DeleteAsync(It.Is<string>(key => key.Contains("/imported/")), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData("file.doc")]
    [InlineData("file.pdf")]
    public async Task ImportRejectsOtherFormatsBeforeStorage(string fileName)
    {
        // Arrange
        byte[] bytes = [1, 2, 3];

        // Act
        var result = await _service.ImportPersonalAsync(fileName, bytes);

        // Assert
        Assert.True(result.IsError);
        _documentContentCodec.Verify(codec => codec.Import(It.IsAny<byte[]>()), Times.Never);
        _documentFileStorage.Verify(storage => storage.UploadAsync(It.IsAny<string>(), It.IsAny<byte[]>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    public DocumentServiceTests()
    {
        ActAs(_owner);
        _unitOfWork
            .Setup(unitOfWork => unitOfWork.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync((ErrorOr<Success>)Result.Success);
        _documentContentCodec
            .Setup(codec => codec.Write(
                It.IsAny<DocumentContent>(),
                It.IsAny<DocumentStyleDefinition?>()))
            .Returns((ErrorOr<byte[]>)new byte[] { 1, 2, 3 });
        _documentFileStorage
            .Setup(storage => storage.UploadAsync(
                It.IsAny<string>(),
                It.IsAny<byte[]>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((ErrorOr<Success>)Result.Success);
        _documentFileStorage
            .Setup(storage => storage.DeleteAsync(
                It.IsAny<string>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((ErrorOr<Success>)Result.Success);

        _service = new DocumentService(
            _currentUserProvider.Object,
            _documentRepository.Object,
            _groupRepository.Object,
            _documentFileStorage.Object,
            _documentContentCodec.Object,
            _unitOfWork.Object,
            _templates.Object);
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
        Assert.NotNull(addedDocument.StorageKey);
        _documentFileStorage.Verify(storage => storage.UploadAsync(
            addedDocument.StorageKey,
            It.IsAny<byte[]>(),
            It.IsAny<CancellationToken>()), Times.Once);
        _documentContentCodec.Verify(codec => codec.Write(
            It.Is<DocumentContent>(content =>
                content.Blocks.Count == 1
                && content.Blocks.Single().Type == DocumentBlockType.Paragraph
                && content.Blocks.Single().Text == string.Empty),
            null), Times.Once);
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
    public async Task GroupDocumentCreatorCanUpdateContent()
    {
        var group = Group.Create("Кафедра", _owner.Id);
        group.AddMember(_owner.Id, _recipient.Id);
        var document = Document.CreateGroupDraft("Работа", group.Id, _recipient.Id, null);
        SetupDocument(document, trackChanges: true);
        SetupGroup(group, _recipient);
        ActAs(_recipient);

        var result = await _service.UpdateAsync(document.Id, new UpdateDocumentRequest
        {
            Title = "Обновлённая работа",
            StyleId = null,
            Content = Content("Текст группы")
        });

        Assert.False(result.IsError);
        Assert.Equal("Обновлённая работа", document.Title);
    }

    [Fact]
    public async Task EditingDocumentWithoutStyleIdKeepsExistingStyle()
    {
        var style = DocumentStyle.CreatePersonal(
            "Мой стиль",
            _owner.Id,
            DocumentStyleDefinition.Gost7322017());
        var document = Document.CreateDraft("Работа", _owner.Id, style.Id);
        SetupDocument(document, trackChanges: true);
        _documentRepository
            .Setup(repository => repository.GetStyleAsync(
                style.Id,
                false,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(style);

        var result = await _service.UpdateAsync(document.Id, new UpdateDocumentRequest
        {
            Title = "Работа с дополнением",
            StyleId = null,
            Content = Content("Старый и новый текст")
        });

        Assert.False(result.IsError);
        Assert.Equal(style.Id, document.StyleId);
        _documentContentCodec.Verify(codec => codec.Write(
            It.IsAny<DocumentContent>(),
            It.Is<DocumentStyleDefinition>(definition =>
                definition.SchemaVersion == DocumentStyleDefinition.CurrentSchemaVersion
                && definition.Layout.Page.MarginLeftMm == style.Definition.Layout.Page.MarginLeftMm
                && definition.BlockStyles.Get(SemanticBlockKind.Body).Paragraph.FontFamily
                    == style.Definition.BlockStyles.Get(SemanticBlockKind.Body).Paragraph.FontFamily)), Times.Once);
    }

    [Fact]
    public async Task EditingContentWithoutTitleKeepsExistingTitle()
    {
        var document = Document.CreateDraft("Исходное название", _owner.Id, null);
        SetupDocument(document, trackChanges: true);

        var result = await _service.UpdateAsync(document.Id, new UpdateDocumentRequest
        {
            Content = Content("Дополненный текст")
        });

        Assert.False(result.IsError);
        Assert.Equal("Исходное название", document.Title);
    }

    [Fact]
    public async Task UpdateRejectsDuplicateBlockIdsBeforeWritingFile()
    {
        var document = Document.CreateDraft("Работа", _owner.Id, null);
        var duplicateId = Guid.CreateVersion7();
        SetupDocument(document, trackChanges: true);

        var result = await _service.UpdateAsync(document.Id, new UpdateDocumentRequest
        {
            Content = new DocumentContent
            {
                Blocks =
                [
                    new DocumentBlock { BlockId = duplicateId, Type = DocumentBlockType.Paragraph, Text = "Первый" },
                    new DocumentBlock { BlockId = duplicateId, Type = DocumentBlockType.Paragraph, Text = "Второй" }
                ]
            }
        });

        Assert.Equal(DocumentErrors.DuplicateBlockIds, result.FirstError);
        _documentContentCodec.Verify(codec => codec.Write(It.IsAny<DocumentContent>(),
            It.IsAny<DocumentStyleDefinition?>()), Times.Never);
        _documentFileStorage.Verify(storage => storage.UploadAsync(It.IsAny<string>(),
            It.IsAny<byte[]>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task GroupAdministratorCanEditAnotherMembersDocument()
    {
        var group = Group.Create("Кафедра", _owner.Id);
        group.AddMember(_owner.Id, _recipient.Id);
        var document = Document.CreateGroupDraft("Работа", group.Id, _recipient.Id, null);
        SetupDocument(document, trackChanges: true);
        SetupGroup(group, _owner);

        var result = await _service.UpdateAsync(document.Id, new UpdateDocumentRequest
        {
            Title = "Проверено администратором",
            Content = Content("Исправление")
        });

        Assert.False(result.IsError);
    }

    [Theory]
    [InlineData(GroupRole.Manager)]
    [InlineData(GroupRole.Reviewer)]
    public async Task ManagerAndReviewerCanOpenAnotherMembersDocument(GroupRole role)
    {
        // Arrange
        var group = Group.Create("Кафедра", _owner.Id);
        group.AddMember(_owner.Id, _recipient.Id);
        group.ChangeMemberRole(_owner.Id, _recipient.Id, role);
        var document = Document.CreateGroupDraft("Работа", group.Id, _owner.Id, null);
        document.AttachContent("documents/group/document.docx");
        SetupGroup(group, _recipient);
        ActAs(_recipient);

        SetupDocument(document, trackChanges: false);
        _documentFileStorage
            .Setup(storage => storage.DownloadAsync(
                document.StorageKey!,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync((ErrorOr<StoredDocumentFile>)new StoredDocumentFile(
                [1, 2, 3],
                "application/vnd.openxmlformats-officedocument.wordprocessingml.document"));
        _documentContentCodec
            .Setup(codec => codec.Read(It.IsAny<byte[]>()))
            .Returns((ErrorOr<DocumentContent>)Content("Текст"));

        // Act
        var opened = await _service.GetAsync(document.Id);
        var downloaded = await _service.DownloadAsync(document.Id);

        // Assert
        Assert.False(opened.IsError);
        Assert.False(downloaded.IsError);
        Assert.Equal(new byte[] { 1, 2, 3 }, downloaded.Value.Content);
    }

    public static IEnumerable<object[]> GroupEditCases()
    {
        foreach (var actor in new[] { "author", "reviewerAuthor", "reviewer", "member", "manager", "admin", "transferredAdmin", "outsider", "formerAuthor" })
            foreach (var applyStyle in new[] { false, true })
                foreach (var visible in new[] { false, true })
                    yield return [actor, applyStyle, visible];
    }

    [Theory]
    [MemberData(nameof(GroupEditCases))]
    public async Task GroupEditingRequiresAuthorMembershipOrManagementRights(
        string actor, bool applyStyle, bool visible)
    {
        // Arrange
        var group = Group.Create("Кафедра", _owner.Id);
        var isAuthor = actor is "author" or "reviewerAuthor" or "formerAuthor";
        if (actor is not "outsider")
            group.AddMember(_owner.Id, _recipient.Id);
        if (actor is "reviewer" or "reviewerAuthor")
            group.ChangeMemberRole(_owner.Id, _recipient.Id, GroupRole.Reviewer);
        if (actor is "manager")
            group.ChangeMemberRole(_owner.Id, _recipient.Id, GroupRole.Manager);
        if (actor is "formerAuthor")
            group.RemoveMember(_recipient.Id, _recipient.Id);
        group.SetMemberDocumentVisibility(_owner.Id, visible);
        if (actor is "transferredAdmin")
        {
            group.RequestAdminTransfer(_owner.Id, _recipient.Id);
            group.AcceptAdminTransfer(_recipient.Id);
        }

        var currentUser = actor is "admin" ? _owner : _recipient;
        var author = isAuthor ? _recipient : NewUser("documentAuthor");
        if (!isAuthor)
            group.AddMember(group.AdminUserId, author.Id);
        var originalStyle = DocumentStyle.CreateSystem("Исходный", DocumentStyleDefinition.Gost7322017());
        var replacementStyle = DocumentStyle.CreateSystem("Новый", DocumentStyleDefinition.Gost7322017());
        var document = Document.CreateGroupDraft("Работа", group.Id, author.Id, originalStyle.Id);
        document.AttachContent("documents/original.docx");
        var originalState = (document.Title, document.StyleId, document.StorageKey, document.UpdatedAtUtc);
        var codec = new OfficeImoDocumentContentCodec();
        var originalFile = codec.Write(Content("Исходный текст"), originalStyle.Definition).Value;
        var storedFile = originalFile.ToArray();
        SetupDocument(document, trackChanges: true);
        SetupGroup(group, currentUser);
        ActAs(currentUser);
        _documentRepository.Setup(repository => repository.GetStyleAsync(
                replacementStyle.Id, false, It.IsAny<CancellationToken>()))
            .ReturnsAsync(replacementStyle);
        _documentFileStorage.Setup(storage => storage.DownloadAsync(
                document.StorageKey!, It.IsAny<CancellationToken>()))
            .ReturnsAsync((ErrorOr<StoredDocumentFile>)new StoredDocumentFile(storedFile, "application/docx"));
        _documentContentCodec.Setup(contentCodec => contentCodec.Read(It.IsAny<byte[]>()))
            .Returns((ErrorOr<DocumentContent>)Content("Исходный текст"));
        var applyStyleRequest = new ApplyDocumentStyleRequest { StyleId = replacementStyle.Id };
        var updateRequest = new UpdateDocumentRequest
        {
            Title = "Изменённая работа",
            StyleId = replacementStyle.Id,
            Content = Content("Изменённый текст")
        };
        var allowed = actor is "author" or "reviewerAuthor" or "manager" or "admin" or "transferredAdmin";
        var canView = actor is "reviewer" || actor is "member" && visible;
        var expectedErrorCode = canView ? "Documents.Forbidden" : "Documents.NotFound";

        // Act
        var errors = applyStyle
            ? (await _service.ApplyStyleAsync(document.Id, applyStyleRequest)).ErrorsOrEmptyList
            : (await _service.UpdateAsync(document.Id, updateRequest)).ErrorsOrEmptyList;

        // Assert
        if (allowed)
        {
            Assert.Empty(errors);
            Assert.Equal(replacementStyle.Id, document.StyleId);
            Assert.NotEqual(originalState.StorageKey, document.StorageKey);
            _unitOfWork.Verify(work => work.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
            return;
        }

        Assert.Equal(expectedErrorCode, Assert.Single(errors).Code);
        Assert.Equal(originalState, (document.Title, document.StyleId, document.StorageKey, document.UpdatedAtUtc));
        Assert.Equal(originalFile, storedFile);
        Assert.Equal("Исходный текст", codec.Read(storedFile).Value.Blocks.Single().Text);
        _documentContentCodec.Verify(contentCodec => contentCodec.Write(
            It.IsAny<DocumentContent>(), It.IsAny<DocumentStyleDefinition?>()), Times.Never);
        _documentFileStorage.Verify(storage => storage.UploadAsync(
            It.IsAny<string>(), It.IsAny<byte[]>(), It.IsAny<CancellationToken>()), Times.Never);
        _documentFileStorage.Verify(storage => storage.DeleteAsync(
            It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        _unitOfWork.Verify(work => work.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task RegularGroupMemberCannotUpdateAnotherUsersDocument()
    {
        var group = Group.Create("Кафедра", _owner.Id);
        group.AddMember(_owner.Id, _recipient.Id);
        group.SetMemberDocumentVisibility(_owner.Id, true);
        var document = Document.CreateGroupDraft("Работа", group.Id, _owner.Id, null);
        SetupDocument(document, trackChanges: true);
        SetupGroup(group, _recipient);
        ActAs(_recipient);

        var result = await _service.UpdateAsync(document.Id, new UpdateDocumentRequest
        {
            Title = "Чужая правка",
            StyleId = null,
            Content = Content("Нельзя изменить")
        });

        Assert.Equal(ErrorType.Forbidden, result.FirstError.Type);
        _documentFileStorage.Verify(storage => storage.UploadAsync(
            It.IsAny<string>(),
            It.IsAny<byte[]>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EditPermissionAllowsUpdatingPersonalDocument(bool sendUnchangedStyle)
    {
        var style = DocumentStyle.CreatePersonal(
            "Стиль владельца",
            _owner.Id,
            DocumentStyleDefinition.Gost7322017());
        var document = Document.CreateDraft("Работа", _owner.Id, style.Id);
        SetupDocument(document, trackChanges: true);
        _documentRepository
            .Setup(repository => repository.GetStyleAsync(
                style.Id,
                false,
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(style);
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
            StyleId = sendUnchangedStyle ? style.Id : null,
            Content = Content("Содержимое")
        });

        Assert.False(result.IsError);
        Assert.Equal("Новая версия", document.Title);
        Assert.Equal(style.Id, document.StyleId);
        Assert.NotNull(document.StorageKey);
    }

    [Theory]
    [InlineData(DocumentAccessLevel.View)]
    [InlineData(DocumentAccessLevel.Comment)]
    public async Task ViewAndCommentPermissionsCannotUpdatePersonalDocument(
        DocumentAccessLevel permission)
    {
        var document = Document.CreateDraft("Работа", _owner.Id, null);
        var access = DocumentUserAccess.Create(_recipient.Id, document.Id, permission);
        SetupDocument(document, trackChanges: true);
        _documentRepository
            .Setup(repository => repository.HasUserAccessAsync(
                document.Id, _recipient.Id, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(access.CanView);
        _documentRepository
            .Setup(repository => repository.HasUserAccessAsync(
                document.Id, _recipient.Id, DocumentAccessLevel.Edit, It.IsAny<CancellationToken>()))
            .ReturnsAsync(access.CanEdit);
        ActAs(_recipient);

        var result = await _service.UpdateAsync(document.Id, new UpdateDocumentRequest
        {
            Title = "Запрещённая правка",
            StyleId = null,
            Content = Content(permission.ToString())
        });

        Assert.Equal(ErrorType.Forbidden, result.FirstError.Type);
        _documentFileStorage.Verify(storage => storage.UploadAsync(
            It.IsAny<string>(),
            It.IsAny<byte[]>(),
            It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ManageGitPermissionCanUpdatePersonalDocument()
    {
        var document = Document.CreateDraft("Работа", _owner.Id, null);
        var access = DocumentUserAccess.Create(
            _recipient.Id,
            document.Id,
            DocumentAccessLevel.ManageGit);
        SetupDocument(document, trackChanges: true);
        _documentRepository
            .Setup(repository => repository.HasUserAccessAsync(
                document.Id, _recipient.Id, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(access.CanView);
        _documentRepository
            .Setup(repository => repository.HasUserAccessAsync(
                document.Id, _recipient.Id, DocumentAccessLevel.Edit, It.IsAny<CancellationToken>()))
            .ReturnsAsync(access.CanEdit);
        ActAs(_recipient);

        var result = await _service.UpdateAsync(document.Id, new UpdateDocumentRequest
        {
            Title = "Правка участника",
            StyleId = null,
            Content = Content("Можно редактировать")
        });

        Assert.False(result.IsError);
        Assert.Equal("Правка участника", document.Title);
    }

    [Fact]
    public async Task ViewerCanOpenPersonalDocumentContent()
    {
        var document = Document.CreateDraft("Работа", _owner.Id, null);
        document.AttachContent("documents/work.docx");
        var expectedContent = Content("Текст документа");
        SetupDocument(document, trackChanges: false);
        _documentRepository
            .Setup(repository => repository.HasUserAccessAsync(
                document.Id, _recipient.Id, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
        _documentFileStorage
            .Setup(storage => storage.DownloadAsync(
                document.StorageKey!, It.IsAny<CancellationToken>()))
            .ReturnsAsync((ErrorOr<StoredDocumentFile>)new StoredDocumentFile(
                new byte[] { 1, 2, 3 }, "application/docx"));
        _documentContentCodec
            .Setup(codec => codec.Read(It.IsAny<byte[]>()))
            .Returns((ErrorOr<DocumentContent>)expectedContent);
        ActAs(_recipient);

        var result = await _service.GetAsync(document.Id);

        Assert.False(result.IsError);
        Assert.Equal("Текст документа", result.Value.Content.Blocks.Single().Text);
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

    [Fact]
    public async Task FailedStyleSaveKeepsTheOldFileAndDeletesOnlyTheNewUpload()
    {
        // Arrange
        var document = Document.CreateDraft("Работа", _owner.Id, null);
        document.AttachContent("documents/original.docx");
        SetupDocument(document, true);
        var style = DocumentStyle.CreatePersonal("Мой стиль", _owner.Id, DocumentStyleDefinition.Gost7322017());
        _documentRepository.Setup(repository => repository.GetStyleAsync(style.Id, false, It.IsAny<CancellationToken>()))
            .ReturnsAsync(style);
        var content = new DocumentContent
        {
            Blocks = [new DocumentBlock
        {
            Type = DocumentBlockType.Paragraph, Text = "Выделено",
            Runs = [new DocumentTextRun { Text = "Выделено", Bold = true }]
        }]
        };
        _documentFileStorage.Setup(storage => storage.DownloadAsync("documents/original.docx", It.IsAny<CancellationToken>()))
            .ReturnsAsync((ErrorOr<StoredDocumentFile>)new StoredDocumentFile([1, 2, 3], "application/docx"));
        _documentContentCodec.Setup(codec => codec.Read(It.IsAny<byte[]>())).Returns((ErrorOr<DocumentContent>)content);
        _unitOfWork.Setup(work => work.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync((ErrorOr<Success>)Error.Failure("Persistence.SaveFailed", "Сбой сохранения"));

        // Act
        var result = await _service.ApplyStyleAsync(document.Id, new ApplyDocumentStyleRequest { StyleId = style.Id });

        // Assert
        Assert.Equal("Persistence.SaveFailed", result.FirstError.Code);
        _documentContentCodec.Verify(codec => codec.Write(content, It.IsAny<DocumentStyleDefinition>()), Times.Once);
        _documentFileStorage.Verify(storage => storage.DeleteAsync("documents/original.docx", It.IsAny<CancellationToken>()), Times.Never);
        _documentFileStorage.Verify(storage => storage.DeleteAsync(It.Is<string>(key => key != "documents/original.docx"),
            It.IsAny<CancellationToken>()), Times.Once);
        _unitOfWork.Verify(work => work.ClearTrackedChanges(), Times.Once);
    }

    [Fact]
    public async Task CreatingFromTemplateSavesItsStructureAndRejectsForeignTemplates()
    {
        var style = DocumentStyle.CreatePersonal("Оформление", _owner.Id, DocumentStyleDefinition.Gost7322017());
        var template = DocumentTemplate.CreatePersonal("Структура", _owner.Id, style, "{}");
        template.ReplaceStructure(new()
        {
            Sections = [new() { Key = "intro", Title = "ВВЕДЕНИЕ", Kind = DocumentSectionKind.Structural }]
        });
        _templates.Setup(repo => repo.GetAsync(template.Id, false, It.IsAny<CancellationToken>())).ReturnsAsync(template);
        _documentRepository.Setup(repo => repo.GetStyleAsync(style.Id, false, It.IsAny<CancellationToken>())).ReturnsAsync(style);
        Document? added = null;
        _documentRepository.Setup(repo => repo.Add(It.IsAny<Document>())).Callback<Document>(document => added = document);
        ActAs(_owner);
        var result = await _service.CreateAsync(new()
        {
            Title = "Работа",
            TemplateId = template.Id
        });
        Assert.False(result.IsError);
        Assert.Equal(template.Id, added!.TemplateId);
        Assert.Equal(style.Id, added.StyleId);
        _documentContentCodec.Verify(codec => codec.Write(It.Is<DocumentContent>(content => content.Blocks.First().Text == "ВВЕДЕНИЕ"), It.IsAny<DocumentStyleDefinition>()), Times.Once);
        ActAs(_recipient);
        Assert.Equal("Documents.TemplateNotFound", (await _service.CreateAsync(new()
        {
            Title = "Чужой",
            TemplateId = template.Id
        })).FirstError.Code);
    }

    [Fact]
    public async Task TemplateStyleCanBeOverriddenWithoutChangingTheTemplateOrAllowingForeignStyles()
    {
        var defaultStyle = DocumentStyle.CreatePersonal("По умолчанию", _owner.Id, DocumentStyleDefinition.Gost7322017());
        var customDefinition = DocumentStyleDefinition.Gost7322017();
        var selected = DocumentStyle.CreatePersonal("Моё оформление", _owner.Id, customDefinition);
        var template = DocumentTemplate.CreatePersonal("Структура", _owner.Id, defaultStyle, "{}");
        template.ReplaceStructure(new()
        {
            Sections = [new() { Key = "chapter", Title = "Моя глава", Kind = DocumentSectionKind.Chapter }]
        });
        _templates.Setup(repo => repo.GetAsync(template.Id, false, It.IsAny<CancellationToken>())).ReturnsAsync(template);
        _documentRepository.Setup(repo => repo.GetStyleAsync(selected.Id, false, It.IsAny<CancellationToken>())).ReturnsAsync(selected);
        Document? added = null;
        _documentRepository.Setup(repo => repo.Add(It.IsAny<Document>())).Callback<Document>(document => added = document);

        var result = await _service.CreateAsync(new()
        {
            Title = "Работа",
            TemplateId = template.Id,
            StyleId = selected.Id
        });

        Assert.False(result.IsError);
        Assert.Equal(selected.Id, added!.StyleId);
        Assert.Equal(template.Id, added.TemplateId);
        Assert.Equal(defaultStyle.Id, template.StyleId);
        _documentContentCodec.Verify(codec => codec.Write(It.Is<DocumentContent>(content => content.Blocks.First().Text == "Моя глава"),
            It.Is<DocumentStyleDefinition>(definition => System.Text.Json.JsonSerializer.Serialize(definition, (System.Text.Json.JsonSerializerOptions?)null)
                == System.Text.Json.JsonSerializer.Serialize(selected.Definition, (System.Text.Json.JsonSerializerOptions?)null))), Times.Once);

        var foreign = DocumentStyle.CreatePersonal("Чужое оформление", _recipient.Id, customDefinition);
        _documentRepository.Setup(repo => repo.GetStyleAsync(foreign.Id, false, It.IsAny<CancellationToken>())).ReturnsAsync(foreign);
        Assert.Equal("Documents.StyleNotFound", (await _service.CreateAsync(new()
        {
            Title = "Работа",
            TemplateId = template.Id,
            StyleId = foreign.Id
        })).FirstError.Code);
        _documentFileStorage.Verify(storage => storage.UploadAsync(It.IsAny<string>(), It.IsAny<byte[]>(), It.IsAny<CancellationToken>()), Times.Once);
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

    private static DocumentContent Content(string text) => new()
    {
        Blocks =
        [
            new DocumentBlock
            {
                Type = DocumentBlockType.Paragraph,
                Text = text
            }
        ]
    };

    private static User NewUser(string name) => User.Create(
        "https://issuer.test",
        name,
        name,
        name,
        email: null,
        emailVerified: false);
}

