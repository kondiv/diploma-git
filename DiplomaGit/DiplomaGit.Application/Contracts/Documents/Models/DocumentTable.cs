// Описывает строки таблицы и оформление её ячеек.
using DiplomaGit.Domain.Documents;

namespace DiplomaGit.Application.Contracts.Documents.Models;

public sealed record DocumentTable
{
    public IReadOnlyList<IReadOnlyList<ParagraphStyleDefinition>>? CellFormatting
    {
        get; init;
    }
    public required IReadOnlyList<IReadOnlyList<string>> Rows
    {
        get; init;
    }
    public bool HeaderRow { get; init; } = true;
}
