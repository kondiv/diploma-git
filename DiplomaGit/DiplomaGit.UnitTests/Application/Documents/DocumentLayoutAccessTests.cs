// Проверяет права расчёта страниц и отсутствие записи файла при обработке черновика.
using DiplomaGit.Application.Common.Interfaces;
using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Application.Documents;
using DiplomaGit.Application.Groups;
using DiplomaGit.Application.Users.Interfaces;
using DiplomaGit.Domain.Documents;
using DiplomaGit.Domain.Users;
using ErrorOr;
using Moq;
using Xunit;

namespace DiplomaGit.UnitTests.Application.Documents;

public sealed class DocumentLayoutAccessTests
{
    private readonly Mock<ICurrentUserProvider> current = new();
    private readonly Mock<IDocumentRepository> documents = new();
    private readonly Mock<IDocumentPaginator> paginator = new();
    private readonly Mock<IDocumentFileStorage> storage = new();
    private readonly Mock<IUnitOfWork> unitOfWork = new();
    private readonly User owner = NewUser("owner");
    private readonly User viewer = NewUser("viewer");
    private readonly DocumentService service;

    public DocumentLayoutAccessTests()
    {
        service = new DocumentService(current.Object, documents.Object, Mock.Of<IGroupRepository>(),
            storage.Object, Mock.Of<IDocumentContentCodec>(), unitOfWork.Object,
            Mock.Of<IDocumentTemplateRepository>(), paginator.Object);
        paginator.Setup(value => value.Calculate(It.IsAny<DocumentContent>(),
            It.IsAny<DocumentStyleDefinition>(), It.IsAny<CancellationToken>())).Returns(new DocumentLayout
            {
                PageWidthMm = 210, PageHeightMm = 297, MarginTopMm = 20, MarginBottomMm = 20,
                MarginLeftMm = 30, MarginRightMm = 15, PageCount = 1, Blocks = []
            });
    }

    [Fact]
    public async Task OwnerCanCalculateDraftWithoutWritingFileOrDatabase()
    {
        var document = Setup(owner);
        var draft = new DocumentContent { Blocks = [new DocumentBlock
        {
            Type = DocumentBlockType.Paragraph, Text = "Несохранённый текст"
        }] };

        var result = await service.CalculateLayoutAsync(document.Id, draft);

        Assert.False(result.IsError);
        paginator.Verify(value => value.Calculate(draft, It.IsAny<DocumentStyleDefinition>(),
            It.IsAny<CancellationToken>()), Times.Once);
        storage.VerifyNoOtherCalls();
        unitOfWork.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ViewerCanReadSavedLayoutButCannotSubmitEditedContent()
    {
        var document = Setup(viewer);
        documents.Setup(repository => repository.HasUserAccessAsync(document.Id, viewer.Id,
            null, It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var saved = await service.CalculateLayoutAsync(document.Id, null);
        var edited = await service.CalculateLayoutAsync(document.Id, new DocumentContent());

        Assert.False(saved.IsError);
        Assert.Equal(ErrorType.Forbidden, edited.FirstError.Type);
        paginator.Verify(value => value.Calculate(It.IsAny<DocumentContent>(),
            It.IsAny<DocumentStyleDefinition>(), It.IsAny<CancellationToken>()), Times.Once);
        storage.VerifyNoOtherCalls();
        unitOfWork.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task NoAccessDoesNotCallPaginatorOrStorage()
    {
        var document = Setup(viewer);

        var result = await service.CalculateLayoutAsync(document.Id, null);

        Assert.Equal(ErrorType.NotFound, result.FirstError.Type);
        paginator.VerifyNoOtherCalls();
        storage.VerifyNoOtherCalls();
        unitOfWork.VerifyNoOtherCalls();
    }

    private Document Setup(User actor)
    {
        var document = Document.CreateDraft("Документ", owner.Id, null);
        documents.Setup(repository => repository.GetAsync(document.Id, false,
            It.IsAny<CancellationToken>())).ReturnsAsync(document);
        current.Setup(provider => provider.GetAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync((ErrorOr<User>)actor);
        return document;
    }

    private static User NewUser(string name) => User.Create("https://issuer.test", name, name, name, null, false);
}
