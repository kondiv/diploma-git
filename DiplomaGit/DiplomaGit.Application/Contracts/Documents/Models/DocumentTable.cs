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

    /// <summary>
    /// Optional objects placed in cells. The matrix, when present, has the same
    /// dimensions as <see cref="Rows"/>. Cell text remains in <see cref="Rows"/>
    /// so existing documents and clients keep their original representation.
    /// </summary>
    public IReadOnlyList<IReadOnlyList<DocumentTableCellContent>>? CellContents
    {
        get; init;
    }

    public bool HeaderRow { get; init; } = true;

    public IReadOnlyList<decimal>? ColumnWidthsPercent { get; init; }

    /// <summary>Minimum row heights; content can expand a row.</summary>
    public IReadOnlyList<decimal>? RowHeightsMm { get; init; }
}
