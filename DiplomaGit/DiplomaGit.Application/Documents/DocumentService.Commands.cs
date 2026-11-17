using DiplomaGit.Application.Contracts.Documents.Requests;
using DiplomaGit.Application.Contracts.Documents.Responses;
using DiplomaGit.Application.Documents.Validation;
using DiplomaGit.Domain.Documents;
using ErrorOr;

namespace DiplomaGit.Application.Documents;

public sealed partial class DocumentService
{
    // Ограниченный набор блокировок не растёт с количеством открытых документов.
    private static readonly SemaphoreSlim[] EditLocks = Enumerable.Range(0, 128).Select(_ => new SemaphoreSlim(1, 1)).ToArray();
    private static SemaphoreSlim EditLock(Guid id) => EditLocks[(int)((uint)id.GetHashCode() % (uint)EditLocks.Length)];

    public async Task<ErrorOr<DocumentEditorResponse>> GetEditorAsync(Guid documentId, CancellationToken cancellationToken = default)
    {
        var details = await GetAsync(documentId, cancellationToken);
        if (details.IsError) return details.Errors;
        var projected = Project(details.Value, null, 0, cancellationToken);
        if (projected.IsError) return projected.Errors;
        return projected.Value with { Comments = commentRepository is null ? []
            : await commentRepository.ListResponsesAsync(documentId, cancellationToken) };
    }

    public async Task<ErrorOr<DocumentEditorResponse>> EditAsync(Guid documentId, EditDocumentRequest command,
        CancellationToken cancellationToken = default)
    {
        var gate = EditLock(documentId);
        await gate.WaitAsync(cancellationToken);
        try
        {
            var context = await GetDocumentContextAsync(documentId, trackChanges: true, cancellationToken);
            if (context.IsError) return context.Errors;
            if (!await CanViewAsync(context.Value, cancellationToken)) return DocumentErrors.NotFound;
            if (!await CanEditAsync(context.Value, cancellationToken)) return DocumentErrors.Forbidden;
            var snapshot = await ReadSnapshotAsync(context.Value.Document, cancellationToken);
            if (snapshot.IsError) return snapshot.Errors;
            if (snapshot.Value.CommitSha != command.ExpectedCommitSha)
                return Error.Conflict("Documents.StaleRevision", "Документ изменён. Обновите его перед повторной правкой.");
            var edited = DocumentEditEngine.ApplyCommands(snapshot.Value.Content, command);
            if (edited.IsError) return edited.Errors;
            var update = new UpdateDocumentRequest
            {
                Content = edited.Value.Content,
                Title = command.Action == "Rename" ? command.Text : null
            };
            var validation = await new UpdateDocumentRequestValidator().ValidateAsync(update, cancellationToken);
            if (!validation.IsValid)
                return validation.Errors.Select(value => Error.Validation(value.ErrorCode, value.ErrorMessage)).ToList();
            var assignedStyle = await GetDocumentStyleAsync(context.Value.Document, cancellationToken);
            byte[]? savedBytes = null;
            if (command.Action == "Rename")
            {
                context.Value.Document.Update(command.Text!, context.Value.Document.StyleId, context.Value.Document.StorageKey!);
                var renamed = await unitOfWork.SaveChangesAsync(cancellationToken);
                if (renamed.IsError)
                {
                    unitOfWork.ClearTrackedChanges();
                    return renamed.Errors;
                }
            }
            else
            {
                if (paginator is null) return Error.Failure("Documents.LayoutUnavailable", "Серверная раскладка недоступна.");
                var definition = edited.Value.Content.ImportedStyle ?? assignedStyle?.Definition ?? DocumentStyleDefinition.Gost7322017();
                try { paginator.Calculate(edited.Value.Content, definition, cancellationToken); }
                catch (ArgumentException exception) { return Error.Validation("Documents.Layout", exception.Message); }
                var saved = await UpdateCoreAsync(documentId, update, cancellationToken,
                    snapshot.Value.FileContent, bytes => savedBytes = bytes);
                if (saved.IsError) return saved.Errors;
            }
            var persisted = savedBytes is null ? snapshot.Value.Content : documentContentCodec.Read(savedBytes);
            if (persisted.IsError) return persisted.Errors;
            if (savedBytes is not null)
                RememberSnapshot(documentId, context.Value.Document.StorageKey!,
                    new DocumentSnapshot(DocumentBlockIdentity.Ensure(persisted.Value), HashContent(savedBytes), savedBytes));
            var details = DocumentMapper.ToDetailsResponse(context.Value.Document,
                DocumentBlockIdentity.Ensure(persisted.Value),
                savedBytes is null ? snapshot.Value.CommitSha : HashContent(savedBytes),
                assignedStyle is null ? null : DocumentMapper.ToStyleResponse(assignedStyle));
            var projected = Project(details, edited.Value.FocusBlockId, edited.Value.FocusOffset, cancellationToken, command.KnownAssets, command.KnownViewId);
            if (projected.IsError) return projected.Errors;
            projected = projected.Value with { Comments = commentRepository is null ? []
                : await commentRepository.ListResponsesAsync(documentId, cancellationToken) };
            var lastCommand = command.Action == "Batch" ? command.Commands![^1] : command;
            if (lastCommand.Action == "ReplaceText" && lastCommand.Text == "[" && edited.Value.FocusBlockId is { } citationBlock
                && edited.Value.Content.Blocks.First(block => block.BlockId == citationBlock).Type != Contracts.Documents.Models.DocumentBlockType.BibliographyItem)
                return projected.Value with { CitationTarget = new EditorCitationTarget(citationBlock, edited.Value.FocusOffset - 1) };
            return lastCommand.Action.Contains("Cell", StringComparison.Ordinal)
                ? projected.Value with { FocusRow = lastCommand.Row, FocusColumn = lastCommand.Column, FocusTablePath = lastCommand.TablePath ?? "" }
                : projected;
        }
        finally { gate.Release(); }
    }

    private ErrorOr<DocumentEditorResponse> Project(DocumentDetailsResponse details, Guid? focus, int offset,
        CancellationToken cancellationToken, IReadOnlyCollection<string>? knownAssets = null, string? knownViewId = null)
    {
        if (paginator is null) return Error.Failure("Documents.LayoutUnavailable", "Серверная раскладка недоступна.");
        var definition = details.Content.ImportedStyle ?? details.Style?.Definition ?? DocumentStyleDefinition.Gost7322017();
        try
        {
            var layout = paginator.Calculate(details.Content, definition, cancellationToken);
            var response = new DocumentEditorResponse
            {
                Sources = DocumentEditEngine.Sources(details.Content),
                Document = details, Html = DocumentEditorProjection.Render(details.Content, layout, definition),
                FocusBlockId = focus, FocusOffset = offset
            };
            return DocumentEditorTransport.Optimize(response, knownAssets, knownViewId);
        }
        catch (ArgumentException exception) { return Error.Validation("Documents.Layout", exception.Message); }
    }
}
