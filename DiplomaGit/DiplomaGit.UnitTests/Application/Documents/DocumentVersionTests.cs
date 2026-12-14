using System.Security.Cryptography;
using DiplomaGit.Application.Common.Interfaces;
using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Application.Contracts.Documents.Requests;
using DiplomaGit.Application.Contracts.Documents.Responses;
using DiplomaGit.Application.Documents;
using DiplomaGit.Application.Groups;
using DiplomaGit.Application.Users.Interfaces;
using DiplomaGit.Domain.Documents;
using DiplomaGit.Domain.Users;
using DiplomaGit.Infrastructure.Documents;
using DiplomaGit.Infrastructure.Storage;
using ErrorOr;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace DiplomaGit.UnitTests.Application.Documents;

// Используются штатный кодек DOCX и настоящий Git в отдельном временном каталоге.
// Провайдер пользователя, БД и рабочее хранилище подменены, внешние сервисы не нужны.
public sealed class DocumentVersionTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("branched-git-");
    private readonly User _student = User.Create("https://issuer.test", "student", "student", "Студент", null, false);
    private readonly User _teacher = User.Create("https://issuer.test", "teacher", "teacher", "Преподаватель", null, false);
    private readonly Mock<ICurrentUserProvider> _current = new();
    private readonly Mock<IDocumentRepository> _documents = new();
    private readonly Mock<IDocumentFileStorage> _files = new();
    private readonly OfficeImoDocumentContentCodec _codec = new();
    private readonly Document _document;
    private readonly DocumentService _service;

    public DocumentVersionTests()
    {
        _document = Document.CreateDraft("Курсовая работа", _student.Id, null);
        _documents.Setup(d => d.GetAsync(_document.Id, false, It.IsAny<CancellationToken>())).ReturnsAsync(_document);
        ActAs(_student);
        _service = CreateService();
    }

    private DocumentService CreateService()
    {
        var config = new ConfigurationManager { ["DocumentVersions:RootPath"] = _root.FullName };
        var store = new GitDocumentVersionStore(config, NullLogger<GitDocumentVersionStore>.Instance);
        return new DocumentService(_current.Object, _documents.Object, Mock.Of<IGroupRepository>(), _files.Object,
            _codec, Mock.Of<IUnitOfWork>(), Mock.Of<IDocumentTemplateRepository>(), versionStore: store);
    }

    [Fact]
    public async Task T08_TwoRealDocxCommitsSurviveRestartAndDownloadPreservesWorkingCopy()
    {
        var original = SetContent("Первая редакция");
        var first = await Save("Введение", original, null);
        var changed = SetContent("Вторая редакция");
        var second = await Save("Уточнены выводы", changed, first.Id);
        Assert.NotEqual(first.Id, second.Id);
        Assert.Equal(40, first.Id.Length);
        Assert.Equal("Студент", first.AuthorName);
        Assert.Equal("Введение", first.Message);

        var reopened = CreateService();
        var history = await reopened.ListVersionsAsync(_document.Id);
        Assert.True(history.Value.CanCreate);
        Assert.Equal(Hash(changed), history.Value.CurrentSha256);
        Assert.Collection(history.Value.Versions, latest =>
        {
            Assert.Equal(2, latest.Number);
            Assert.Equal(second, latest);
            Assert.True(latest.IsCurrent);
        }, previous =>
        {
            Assert.Equal(1, previous.Number);
            Assert.False(previous.IsCurrent);
            Assert.Equal(first with { IsCurrent = false }, previous);
        });

        var old = await reopened.DownloadVersionAsync(_document.Id, first.Id);
        Assert.Equal(original, old.Value.Content);
        Assert.Equal(Hash(original), first.Sha256);
        Assert.Equal(original.LongLength, first.SizeBytes);
        var preview = await reopened.PreviewVersionAsync(_document.Id, first.Id);
        Assert.Contains(preview.Value.Blocks, b => b.Text == "Первая редакция");
        Assert.Equal(changed, (await reopened.DownloadAsync(_document.Id)).Value.Content);
        Assert.Equal(changed, (await reopened.DownloadVersionAsync(_document.Id, second.Id)).Value.Content);
        _files.Verify(f => f.UploadAsync(It.IsAny<string>(), It.IsAny<byte[]>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ReadOnlyUserCanReadButNotCommitAndRevocationHidesAllVersions()
    {
        var bytes = SetContent("Доступ для проверки");
        var first = await Save("Черновик", bytes, null);
        ActAs(_teacher);
        GrantRead(true);
        var history = await _service.ListVersionsAsync(_document.Id);
        Assert.False(history.Value.CanCreate);
        Assert.Equal(bytes, (await _service.DownloadVersionAsync(_document.Id, first.Id)).Value.Content);
        var forbidden = await _service.CreateVersionAsync(_document.Id, new("Изменения", Hash(bytes), first.Id));
        Assert.Equal(ErrorType.Forbidden, forbidden.FirstError.Type);

        GrantRead(false);
        Assert.Equal(ErrorType.NotFound, (await _service.ListVersionsAsync(_document.Id)).FirstError.Type);
        Assert.Equal(ErrorType.NotFound, (await _service.PreviewVersionAsync(_document.Id, first.Id)).FirstError.Type);
        Assert.Equal(ErrorType.NotFound, (await _service.DownloadVersionAsync(_document.Id, first.Id)).FirstError.Type);
    }

    [Fact]
    public async Task ConcurrentCommitsDuplicateStaleWorkingCopyAndStaleHeadDoNotOverwriteHistory()
    {
        var bytes = SetContent("Первый текст");
        var request = new CreateDocumentVersionRequest("Исходный текст", Hash(bytes), null);
        var results = await Task.WhenAll(_service.CreateVersionAsync(_document.Id, request),
            _service.CreateVersionAsync(_document.Id, request));
        var first = Assert.Single(results, item => !item.IsError).Value;
        Assert.Equal(ErrorType.Conflict, Assert.Single(results, item => item.IsError).FirstError.Type);
        var duplicate = await _service.CreateVersionAsync(_document.Id, request with { ExpectedHead = first.Id });
        Assert.Equal(DocumentErrors.UnchangedVersion, duplicate.FirstError);

        var changed = SetContent("Изменение");
        var staleFile = await _service.CreateVersionAsync(_document.Id, request with { ExpectedHead = first.Id });
        var staleHead = await _service.CreateVersionAsync(_document.Id, request with { ExpectedSha256 = Hash(changed) });
        Assert.Equal(DocumentErrors.StaleVersion, staleFile.FirstError);
        Assert.Equal(DocumentErrors.StaleVersion, staleHead.FirstError);
        Assert.Single((await _service.ListVersionsAsync(_document.Id)).Value.Versions);
    }

    [Fact]
    public async Task RejectsInvalidMessageAndOnlyReturnsFullCommitIdsOfThisDocument()
    {
        var bytes = SetContent("Основная часть");
        foreach (var message in new[] { " ", "два\nабзаца", new string('я', 201) })
        {
            var invalid = await _service.CreateVersionAsync(_document.Id, new(message, Hash(bytes), null));
            Assert.Equal(ErrorType.Validation, invalid.FirstError.Type);
        }
        var first = await Save("Первая", bytes, null);
        var other = Document.CreateDraft("Другая работа", _student.Id, null);
        _documents.Setup(d => d.GetAsync(other.Id, false, It.IsAny<CancellationToken>())).ReturnsAsync(other);
        Assert.Equal(ErrorType.NotFound, (await _service.DownloadVersionAsync(other.Id, first.Id)).FirstError.Type);
        Assert.Equal(ErrorType.NotFound, (await _service.DownloadVersionAsync(_document.Id, first.Id[..8])).FirstError.Type);
        Assert.Equal(ErrorType.NotFound, (await _service.DownloadVersionAsync(_document.Id, new string('f', 40))).FirstError.Type);
    }

    private void ActAs(User user) =>
        _current.Setup(p => p.GetAsync(It.IsAny<CancellationToken>())).ReturnsAsync((ErrorOr<User>)user);

    private void GrantRead(bool allowed) =>
        _documents.Setup(d => d.HasUserAccessAsync(_document.Id, _teacher.Id, null,
            It.IsAny<CancellationToken>())).ReturnsAsync(allowed);

    private byte[] SetContent(string text)
    {
        var encoded = _codec.Write(new DocumentContent
        {
            Blocks = [new DocumentBlock { Type = DocumentBlockType.Paragraph, Text = text }]
        });
        Assert.False(encoded.IsError);
        var key = $"documents/{_document.Id:N}/{Guid.CreateVersion7():N}.docx";
        _document.Update(_document.Title, null, key);
        _files.Setup(f => f.DownloadAsync(key, It.IsAny<CancellationToken>()))
            .ReturnsAsync((ErrorOr<StoredDocumentFile>)new StoredDocumentFile(encoded.Value,
                "application/vnd.openxmlformats-officedocument.wordprocessingml.document"));
        return encoded.Value;
    }

    private async Task<DocumentVersionResponse> Save(string message, byte[] bytes, string? head)
    {
        var result = await _service.CreateVersionAsync(_document.Id, new(message, Hash(bytes), head));
        Assert.False(result.IsError, result.IsError ? result.FirstError.Description : "");
        return result.Value;
    }

    private static string Hash(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    public void Dispose()
    {
        foreach (var file in _root.EnumerateFiles("*", SearchOption.AllDirectories)) file.IsReadOnly = false;
        _root.Delete(recursive: true);
    }
}
