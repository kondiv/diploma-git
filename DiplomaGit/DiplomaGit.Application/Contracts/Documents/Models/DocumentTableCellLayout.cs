// Передаёт границы строк ячейки, чтобы браузер не рассчитывал перенос её текста самостоятельно.
namespace DiplomaGit.Application.Contracts.Documents.Models;

public sealed record DocumentTableCellLayout(int ColumnIndex, IReadOnlyList<DocumentLineLayout> Lines)
{
    public DiplomaGit.Domain.Documents.ParagraphStyleDefinition? Paragraph { get; init; }
}
