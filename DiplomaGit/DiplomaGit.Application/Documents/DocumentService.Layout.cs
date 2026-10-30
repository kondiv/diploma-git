// Проверяет доступ и вычисляет страницы сохранённого или ещё не сохранённого документа.
using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Domain.Documents;
using ErrorOr;

namespace DiplomaGit.Application.Documents;

public sealed partial class DocumentService
{
    public async Task<ErrorOr<DocumentLayout>> CalculateLayoutAsync(
        Guid documentId,
        DocumentContent? draftContent,
        CancellationToken cancellationToken = default)
    {
        var context = await GetDocumentContextAsync(documentId, trackChanges: false, cancellationToken);
        if (context.IsError)
        {
            return context.Errors;
        }

        if (!await CanViewAsync(context.Value, cancellationToken))
        {
            return DocumentErrors.NotFound;
        }

        if (draftContent is not null && !await CanEditAsync(context.Value, cancellationToken))
        {
            return DocumentErrors.Forbidden;
        }

        var content = draftContent;
        DocumentStyleDefinition? definition = null;
        if (content is null || IsImportedDocument(context.Value.Document))
        {
            var saved = await ReadContentAsync(context.Value.Document, cancellationToken);
            if (saved.IsError)
            {
                return saved.Errors;
            }

            content ??= saved.Value;
            definition = saved.Value.ImportedStyle;
        }

        var assigned = await GetDocumentStyleAsync(context.Value.Document, cancellationToken);
        definition ??= assigned?.Definition ?? DocumentStyleDefinition.Gost7322017();
        if (paginator is null)
        {
            return Error.Failure("Documents.LayoutUnavailable", "Серверный расчёт страниц недоступен.");
        }

        try
        {
            return paginator.Calculate(content, definition, cancellationToken);
        }
        catch (ArgumentException exception)
        {
            return Error.Validation("Documents.Layout", exception.Message);
        }
    }
}
