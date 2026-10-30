// Задаёт серверную позицию строки таблицы, включая её высоту и страницу.
namespace DiplomaGit.Application.Contracts.Documents.Models;

public sealed record DocumentTableRowLayout(
    int RowIndex,
    int PageIndex,
    double TopMm,
    double HeightMm)
{
    public IReadOnlyList<DocumentTableCellLayout> Cells { get; init; } = [];
    public double? RepeatedHeaderTopMm { get; init; }
    public int EndPageIndex { get; init; }
}
