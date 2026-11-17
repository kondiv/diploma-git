// Хранит измеренные строки ячейки и её внутренний верхний отступ.
namespace DiplomaGit.Infrastructure.Documents;

internal sealed record MeasuredTableCell(
    int ColumnIndex,
    double InsetTopMm,
    double InsetBottomMm,
    IReadOnlyList<MeasuredDocumentLine> Lines,
    double EmbeddedHeightMm = 0)
{
    public DiplomaGit.Domain.Documents.ParagraphStyleDefinition? Paragraph { get; init; }
}
