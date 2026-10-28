// Возвращает строки ячеек и конец таблицы после возможного переноса внутри высокой строки.
using DiplomaGit.Application.Contracts.Documents.Models;

namespace DiplomaGit.Infrastructure.Documents;

internal sealed record PlacedTableCells(
    IReadOnlyList<DocumentTableCellLayout> Cells,
    int EndPageIndex,
    double EndTopMm);
