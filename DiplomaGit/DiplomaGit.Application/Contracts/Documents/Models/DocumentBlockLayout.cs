// Содержит рассчитанные сервером позиции строк и строк таблицы для одного логического блока.
namespace DiplomaGit.Application.Contracts.Documents.Models;

public sealed record DocumentBlockLayout
{
    public DiplomaGit.Domain.Documents.ParagraphStyleDefinition? Paragraph { get; init; }
    public required int BlockIndex { get; init; }
    public required int PageIndex { get; init; }
    public required double TopMm { get; init; }
    public required double HeightMm { get; init; }
    public required double WidthMm { get; init; }
    public required double LineHeightMm { get; init; }
    public required string FontFamily { get; init; }
    public string? CaptionText { get; init; }
    public DiplomaGit.Domain.Documents.ParagraphStyleDefinition? CaptionParagraph { get; init; }
    public double CaptionHeightMm { get; init; }
    public bool CaptionAbove { get; init; }
    public bool KeepTableTogether { get; init; }
    public string? Marker { get; init; }
    public double ObjectWidthMm { get; init; }
    public double ObjectHeightMm { get; init; }
    public IReadOnlyList<DocumentContentsEntryLayout> ContentsEntries { get; init; } = [];
    public IReadOnlyList<DocumentLineLayout> Lines { get; init; } = [];
    public IReadOnlyList<DocumentTableContinuationLayout> TableContinuations { get; init; } = [];
    public IReadOnlyList<DocumentTableRowLayout> Rows { get; init; } = [];
}
