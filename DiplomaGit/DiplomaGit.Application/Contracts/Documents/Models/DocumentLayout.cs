// Описывает серверные размеры листа и размещение блоков без браузерных координат.
namespace DiplomaGit.Application.Contracts.Documents.Models;

public sealed record DocumentLayout
{
    public int SchemaVersion { get; init; } = 1;
    public IReadOnlyList<DocumentPageLayout> Pages { get; init; } = [];
    public required double PageWidthMm { get; init; }
    public required double PageHeightMm { get; init; }
    public required double MarginTopMm { get; init; }
    public required double MarginBottomMm { get; init; }
    public required double MarginLeftMm { get; init; }
    public required double MarginRightMm { get; init; }
    public required int PageCount { get; init; }
    public required IReadOnlyList<DocumentBlockLayout> Blocks { get; init; }
    public IReadOnlyCollection<string> Warnings { get; init; } = [];
}
