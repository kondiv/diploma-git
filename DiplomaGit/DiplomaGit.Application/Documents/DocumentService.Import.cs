// Импортирует личный DOCX с новым извлечённым стилем или выбранным доступным профилем.
using System.Globalization;
using DiplomaGit.Application.Contracts.Documents.Responses;
using DiplomaGit.Domain.Documents;
using ErrorOr;

namespace DiplomaGit.Application.Documents;

public sealed partial class DocumentService
{
    public Task<ErrorOr<DocumentResponse>> ImportPersonalAsync(
        string fileName, byte[] content, Guid? styleId = null, CancellationToken cancellationToken = default) =>
        ImportPersonalAsync(fileName, content, styleId, null, null, cancellationToken);


    public async Task<ErrorOr<DocumentResponse>> ImportPersonalAsync(
        string fileName, byte[] content, Guid? styleId, string? title, string? styleName,
        CancellationToken cancellationToken = default)
    {
        var user = await currentUserProvider.GetAsync(cancellationToken);
        if (user.IsError)
        {
            return user.Errors;
        }

        if (!IsValidImportFile(fileName, content))
        {
            return DocumentErrors.InvalidImport;
        }

        var selectedStyle = await GetAllowedStyleAsync(styleId, user.Value.Id, null, cancellationToken);
        if (selectedStyle.IsError)
        {
            return selectedStyle.Errors;
        }

        var imported = documentContentCodec.Import(content);
        if (imported.IsError)
        {
            return imported.Errors;
        }

        title = string.IsNullOrWhiteSpace(title) ? CreateImportedDocumentTitle(fileName) : title.Trim();
        if (title.Length > DocumentConstraints.TitleMaxLength || styleName?.Length > DocumentConstraints.DefinitionNameMaxLength)
            return Error.Validation("Documents.ImportName", "Название превышает допустимую длину.");
        var style = selectedStyle.Value;
        if (style is null)
        {
            styleName = string.IsNullOrWhiteSpace(styleName) ? CreateImportedStyleName(title) : styleName.Trim();
            style = DocumentStyle.CreatePersonal(styleName, user.Value.Id, imported.Value.Definition);
        }
        else
        {
            imported = documentContentCodec.ApplyImportedStyle(imported.Value, style.Definition);
            if (imported.IsError)
            {
                return imported.Errors;
            }
        }

        var document = Document.CreateDraft(title, user.Value.Id, style.Id);
        var storageKey = imported.Value.IsNative
            ? CreateStorageKey(document.Id)
            : CreateImportedStorageKey(document.Id);

        var upload = await documentFileStorage.UploadAsync(
            storageKey,
            imported.Value.Content,
            cancellationToken);

        if (upload.IsError)
        {
            return upload.Errors;
        }

        document.AttachContent(storageKey);
        if (styleId is null)
        {
            documentRepository.AddStyle(style);
        }

        documentRepository.Add(document);

        var saved = await unitOfWork.SaveChangesAsync(cancellationToken);
        if (!saved.IsError)
        {
            return DocumentMapper.ToResponse(document);
        }

        unitOfWork.ClearTrackedChanges();
        await documentFileStorage.DeleteAsync(storageKey, cancellationToken);
        return saved.Errors;
    }

    private static bool IsValidImportFile(string fileName, byte[] content)
    {
        var hasDocxExtension = string.Equals(
            Path.GetExtension(fileName),
            ".docx",
            StringComparison.OrdinalIgnoreCase);

        return hasDocxExtension
            && content.Length > 0;
    }

    private static string CreateImportedDocumentTitle(string fileName)
    {
        var normalizedFileName = fileName.Replace('\\', '/');
        var title = Path.GetFileNameWithoutExtension(normalizedFileName).Trim();

        if (title.Length == 0)
        {
            return "Импортированный документ";
        }

        return title[..Math.Min(title.Length, DocumentConstraints.TitleMaxLength)];
    }

    private static string CreateImportedStyleName(string title)
    {
        var dateSuffix = DateTime.UtcNow.ToString(
            "_yyyy-MM-dd_HH-mm-ss",
            CultureInfo.InvariantCulture);
        var maxTitleLength = DocumentConstraints.DefinitionNameMaxLength - dateSuffix.Length;
        var shortenedTitle = title[..Math.Min(title.Length, maxTitleLength)];

        return shortenedTitle + dateSuffix;
    }

    private static bool IsImportedDocument(Document document) =>
        document.StorageKey?.Contains("/imported/", StringComparison.Ordinal) == true;

    private static string CreateImportedStorageKey(Guid documentId) =>
        $"documents/{documentId:N}/imported/{Guid.CreateVersion7():N}.docx";
}
