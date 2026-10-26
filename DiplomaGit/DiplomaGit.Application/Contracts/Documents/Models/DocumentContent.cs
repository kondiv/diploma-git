// Описывает содержимое документа, передаваемое между сервером и редактором.
using DiplomaGit.Domain.Documents;

namespace DiplomaGit.Application.Contracts.Documents.Models;

public sealed record DocumentContent
{
    public IReadOnlyCollection<string> ImportWarnings { get; init; } = [];
    public DocumentStyleDefinition? ImportedStyle
    {
        get; init;
    }

    public IReadOnlyCollection<DocumentBlock> Blocks { get; init; } = [];

}
