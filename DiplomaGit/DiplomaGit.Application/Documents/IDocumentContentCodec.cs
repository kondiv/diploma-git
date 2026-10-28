// Задаёт операции чтения, записи и импорта содержимого DOCX.
using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Domain.Documents;
using ErrorOr;

namespace DiplomaGit.Application.Documents;

public interface IDocumentContentCodec
{
    ErrorOr<ImportedDocument> Import(byte[] content);

    ErrorOr<ImportedDocument> ApplyImportedStyle(ImportedDocument document, DocumentStyleDefinition style);

    ErrorOr<byte[]> UpdateImported(byte[] original, DocumentContent content);

    ErrorOr<byte[]> Write(
        DocumentContent content,
        DocumentStyleDefinition? style = null);

    ErrorOr<DocumentContent> Read(byte[] content);
}
