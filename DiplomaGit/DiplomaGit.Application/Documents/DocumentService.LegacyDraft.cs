using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Application.Contracts.Documents.Requests;
using DiplomaGit.Application.Contracts.Documents.Responses;
using DiplomaGit.Application.Documents.Validation;
using DiplomaGit.Domain.Documents;
using ErrorOr;

namespace DiplomaGit.Application.Documents;

public sealed partial class DocumentService
{
    public async Task<ErrorOr<DocumentResponse>> MigrateDraftAsync(MigrateDocumentDraftRequest request, CancellationToken cancellationToken = default)
    {
        var user = await currentUserProvider.GetAsync(cancellationToken);
        if (user.IsError) return user.Errors;
        var blocks = new List<DocumentBlock>();
        foreach (var legacy in request.Blocks)
        {
            if (string.IsNullOrWhiteSpace(legacy.Type) || legacy.Type.Split('-').Any(string.IsNullOrWhiteSpace))
                return Error.Validation("Documents.LegacyDraft", "Некорректный тип блока.");
            var typeName = legacy.Type switch
            {
                "body" => "Paragraph", "structural-heading" => "StructuralHeading", "table-of-contents" => "TableOfContents",
                _ => string.Concat(legacy.Type.Split('-').Select(part => char.ToUpperInvariant(part[0]) + part[1..]))
            };
            if (!Enum.TryParse<DocumentBlockType>(typeName, out var type))
                return Error.Validation("Documents.LegacyDraft", "В черновике есть неподдерживаемый тип блока.");
            var source = legacy.Source;
            blocks.Add(new DocumentBlock
            {
                BlockId = Guid.CreateVersion7(), Type = type, Text = legacy.Text,
                Runs = source?.Runs, ListId = source?.ListId, ListLevel = source?.ListLevel,
                ListStartAt = source?.ListStartAt, Bookmark = source?.Bookmark, Caption = source?.Caption,
                CaptionPrefix = source?.CaptionPrefix, Table = source?.Table, Image = source?.Image, PageSetup = source?.PageSetup
            });
        }
        var content = new DocumentContent { Blocks = blocks };
        var validation = await new UpdateDocumentRequestValidator().ValidateAsync(new UpdateDocumentRequest
        {
            Title = request.Title, Content = content
        }, cancellationToken);
        if (!validation.IsValid)
            return validation.Errors.Select(value => Error.Validation(value.ErrorCode, value.ErrorMessage)).ToList();
        var encoded = documentContentCodec.Write(content, DocumentStyleDefinition.Gost7322017());
        if (encoded.IsError) return encoded.Errors;
        var document = Document.CreateDraft(request.Title, user.Value.Id, null);
        var key = CreateStorageKey(document.Id);
        var uploaded = await documentFileStorage.UploadAsync(key, encoded.Value, cancellationToken);
        if (uploaded.IsError) return uploaded.Errors;
        document.AttachContent(key);
        documentRepository.Add(document);
        var saved = await unitOfWork.SaveChangesAsync(cancellationToken);
        if (!saved.IsError) return DocumentMapper.ToResponse(document);
        unitOfWork.ClearTrackedChanges();
        await documentFileStorage.DeleteAsync(key, cancellationToken);
        return saved.Errors;
    }
}
