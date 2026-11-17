// Объединяет измерения одного блока перед его размещением на физических страницах.
using DiplomaGit.Domain.Documents;

namespace DiplomaGit.Infrastructure.Documents;

internal sealed record MeasuredDocumentBlock
{
    public required ParagraphStyleDefinition Style { get; init; }
    public required double WidthMm { get; init; }
    public IReadOnlyList<MeasuredDocumentLine> Lines { get; init; } = [];
    public IReadOnlyList<MeasuredTableRow> TableRows { get; init; } = [];
    public double ObjectHeightMm { get; init; }
    public double ObjectWidthMm { get; init; }
    public string? CaptionText { get; init; }
    public ParagraphStyleDefinition? CaptionParagraph { get; init; }
    public double CaptionHeightMm { get; init; }
    public bool CaptionAbove { get; init; }
    public string? Marker { get; init; }
    public double HeightMm => Lines.Sum(line => line.HeightMm) + TableRows.Sum(row => row.HeightMm)
        + ObjectHeightMm + CaptionHeightMm;
}
