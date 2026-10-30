// Задаёт единый расчёт страниц для API редактора и записи DOCX.
using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Domain.Documents;

namespace DiplomaGit.Application.Documents;

public interface IDocumentPaginator
{
    DocumentLayout Calculate(
        DocumentContent content,
        DocumentStyleDefinition style,
        CancellationToken cancellationToken = default);
}
