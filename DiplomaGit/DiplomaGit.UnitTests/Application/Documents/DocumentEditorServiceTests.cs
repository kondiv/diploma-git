using DiplomaGit.Application.Common.Interfaces;
using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Application.Contracts.Documents.Requests;
using DiplomaGit.Application.Documents;
using DiplomaGit.Application.Groups;
using DiplomaGit.Application.Users.Interfaces;
using DiplomaGit.Domain.Documents;
using DiplomaGit.Domain.Users;
using DiplomaGit.Infrastructure.Documents;
using ErrorOr;
using Moq;
using Xunit;

namespace DiplomaGit.UnitTests.Application.Documents;

public sealed class DocumentEditorServiceTests
{
    private readonly Mock<ICurrentUserProvider> current = new();
    private readonly Mock<IDocumentRepository> repository = new();
    private readonly Mock<IDocumentFileStorage> storage = new();
    private readonly Mock<IUnitOfWork> unit = new();
    private readonly OfficeImoDocumentContentCodec codec = new();
    private readonly Dictionary<string, byte[]> files = [];
    private readonly User owner = User.Create("https://issuer.test", "owner", "Owner", "owner", null, false);
    private readonly Guid blockId = Guid.CreateVersion7();
    private readonly Document document;
    private readonly DocumentService service;

    public DocumentEditorServiceTests()
    {
        document = Document.CreateDraft("Документ", owner.Id, null);
        document.AttachContent("original.docx");
        files["original.docx"] = codec.Write(new DocumentContent { Blocks = [new DocumentBlock
        {
            BlockId = blockId, Type = DocumentBlockType.Paragraph, Text = "Начало"
        }] }).Value;
        current.Setup(value => value.GetAsync(It.IsAny<CancellationToken>())).ReturnsAsync((ErrorOr<User>)owner);
        repository.Setup(value => value.GetAsync(document.Id, It.IsAny<bool>(), It.IsAny<CancellationToken>())).ReturnsAsync(document);
        storage.Setup(value => value.DownloadAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((string key, CancellationToken _) => (ErrorOr<StoredDocumentFile>)new StoredDocumentFile(files[key], "application/docx"));
        storage.Setup(value => value.UploadAsync(It.IsAny<string>(), It.IsAny<byte[]>(), It.IsAny<CancellationToken>()))
            .Callback<string, byte[], CancellationToken>((key, bytes, _) => files[key] = bytes)
            .ReturnsAsync((ErrorOr<Success>)Result.Success);
        storage.Setup(value => value.DeleteAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((ErrorOr<Success>)Result.Success);
        unit.Setup(value => value.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync((ErrorOr<Success>)Result.Success);
        service = new DocumentService(current.Object, repository.Object, Mock.Of<IGroupRepository>(), storage.Object,
            codec, unit.Object, Mock.Of<IDocumentTemplateRepository>(), new ServerDocumentPaginator());
    }

    [Fact]
    public async Task CommandReadsAuthoritativeFileAndReturnsSavedContentAndProjection()
    {
        var initial = await service.GetEditorAsync(document.Id);
        var result = await service.EditAsync(document.Id, Command(initial.Value.Document.CommitSha));
        Assert.False(result.IsError);
        Assert.Equal("Начало!", Assert.Single(result.Value.Document.Content.Blocks).Text);
        var reopened = codec.Read(files[document.StorageKey!]);
        Assert.Equal("Начало!", Assert.Single(reopened.Value.Blocks).Text);
        Assert.Contains("Начало!", result.Value.Html + string.Concat(result.Value.Fragments?.Values ?? []));
        Assert.NotEqual(initial.Value.Document.CommitSha, result.Value.Document.CommitSha);
    }

    [Fact]
    public async Task StaleCommandDoesNotOverwriteAStoredDocument()
    {
        var initial = await service.GetEditorAsync(document.Id);
        Assert.False((await service.EditAsync(document.Id, Command(initial.Value.Document.CommitSha))).IsError);
        var stale = await service.EditAsync(document.Id, Command(initial.Value.Document.CommitSha));
        Assert.True(stale.IsError);
        Assert.Equal("Documents.StaleRevision", stale.FirstError.Code);
        Assert.Equal("Начало!", Assert.Single(codec.Read(files[document.StorageKey!]).Value.Blocks).Text);
        unit.Verify(value => value.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ViewerCanReadProjectionButCannotIssueEditingCommands()
    {
        var viewer = User.Create("https://issuer.test", "viewer", "Viewer", "viewer", null, false);
        current.Setup(value => value.GetAsync(It.IsAny<CancellationToken>())).ReturnsAsync((ErrorOr<User>)viewer);
        repository.Setup(value => value.HasUserAccessAsync(document.Id, viewer.Id, null, It.IsAny<CancellationToken>())).ReturnsAsync(true);
        var projection = await service.GetEditorAsync(document.Id);
        Assert.False(projection.IsError);
        var edit = await service.EditAsync(document.Id, Command(projection.Value.Document.CommitSha));
        Assert.Equal(DocumentErrors.Forbidden, edit.FirstError);
        unit.Verify(value => value.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task OutsiderCannotReadOrModifyDocument()
    {
        var outsider = User.Create("https://issuer.test", "outsider", "Outsider", "outsider", null, false);
        current.Setup(value => value.GetAsync(It.IsAny<CancellationToken>())).ReturnsAsync((ErrorOr<User>)outsider);
        Assert.Equal(DocumentErrors.NotFound, (await service.GetEditorAsync(document.Id)).FirstError);
        Assert.Equal(DocumentErrors.NotFound, (await service.EditAsync(document.Id, Command("unknown"))).FirstError);
        storage.Verify(value => value.UploadAsync(It.IsAny<string>(), It.IsAny<byte[]>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task RenamingDoesNotRewriteOriginalDocx()
    {
        var initial = await service.GetEditorAsync(document.Id);
        var result = await service.EditAsync(document.Id, Command(initial.Value.Document.CommitSha) with { Action = "Rename", Text = "Новое название" });
        Assert.False(result.IsError);
        Assert.Equal("Новое название", result.Value.Document.Title);
        Assert.Equal(initial.Value.Document.CommitSha, result.Value.Document.CommitSha);
        storage.Verify(value => value.UploadAsync(It.IsAny<string>(), It.IsAny<byte[]>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task TypingBatchSavesOnceAndReusesAlreadyReadOriginal()
    {
        var initial = await service.GetEditorAsync(document.Id);
        storage.Invocations.Clear();
        var commands = Enumerable.Range(0, 64).Select(index => Command(initial.Value.Document.CommitSha) with
        {
            ContinueFromPrevious = index > 0
        }).ToArray();
        var result = await service.EditAsync(document.Id, new EditDocumentRequest
        {
            Action = "Batch", ExpectedCommitSha = initial.Value.Document.CommitSha, Commands = commands
        });
        Assert.False(result.IsError);
        Assert.Equal("Начало" + new string('!', 64), result.Value.Document.Content.Blocks.Single().Text);
        storage.Verify(value => value.DownloadAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        storage.Verify(value => value.UploadAsync(It.IsAny<string>(), It.IsAny<byte[]>(), It.IsAny<CancellationToken>()), Times.Once);
        unit.Verify(value => value.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task InvalidTypingBatchIsAtomicAndDoesNotSaveEarlierOperations()
    {
        var initial = await service.GetEditorAsync(document.Id);
        var first = Command(initial.Value.Document.CommitSha);
        var result = await service.EditAsync(document.Id, new EditDocumentRequest
        {
            Action = "Batch", ExpectedCommitSha = initial.Value.Document.CommitSha,
            Commands = [first, first with { Start = 1000, End = 1000 }]
        });
        Assert.True(result.IsError);
        Assert.Equal("Начало", codec.Read(files[document.StorageKey!]).Value.Blocks.Single().Text);
        storage.Verify(value => value.UploadAsync(It.IsAny<string>(), It.IsAny<byte[]>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task EditingAfterSaveUsesSnapshotOfNewStorageKeyAndRetainsBothChanges()
    {
        var initial = await service.GetEditorAsync(document.Id);
        var first = await service.EditAsync(document.Id, Command(initial.Value.Document.CommitSha));
        storage.Invocations.Clear();
        var second = await service.EditAsync(document.Id, Command(first.Value.Document.CommitSha) with { Start = 7, End = 7 });
        Assert.False(second.IsError);
        Assert.Equal("Начало!!", second.Value.Document.Content.Blocks.Single().Text);
        Assert.Equal("Начало!!", codec.Read(files[document.StorageKey!]).Value.Blocks.Single().Text);
        storage.Verify(value => value.DownloadAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task TypingReturnsOnlyChangedMarkupWhenClientHasPreviousView()
    {
        var initial = await service.GetEditorAsync(document.Id);
        Assert.NotNull(initial.Value.ViewId);
        var result = await service.EditAsync(document.Id, Command(initial.Value.Document.CommitSha) with
        {
            KnownViewId = initial.Value.ViewId
        });
        Assert.False(result.IsError);
        Assert.Empty(result.Value.Html);
        var fragment = Assert.Single(result.Value.Fragments!);
        Assert.Equal("block:" + blockId, fragment.Key);
        Assert.Contains("Начало!", fragment.Value);
        Assert.Equal(initial.Value.FragmentOrder, result.Value.FragmentOrder);
    }

    private EditDocumentRequest Command(string revision) => new()
    {
        Action = "ReplaceText", ExpectedCommitSha = revision, BlockId = blockId, Start = 6, End = 6, Text = "!"
    };
}
