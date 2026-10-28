// Объединяет измерения ячеек и итоговую высоту строки таблицы.
namespace DiplomaGit.Infrastructure.Documents;

internal sealed record MeasuredTableRow(double HeightMm, IReadOnlyList<MeasuredTableCell> Cells);
