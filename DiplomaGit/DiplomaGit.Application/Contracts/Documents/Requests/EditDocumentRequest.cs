using DiplomaGit.Application.Contracts.Documents.Models;
using DiplomaGit.Domain.Documents;

namespace DiplomaGit.Application.Contracts.Documents.Requests;

/// <summary>Намерение пользователя. Содержимое и исходные метаданные читает сервер.</summary>
public sealed record EditDocumentRequest
{
    public required string ExpectedCommitSha { get; init; }
    public IReadOnlyList<EditDocumentRequest>? Commands { get; init; }
    public string? KnownViewId { get; init; }
    public bool ContinueFromPrevious { get; init; }
    public IReadOnlyCollection<string> KnownAssets { get; init; } = [];
    public required string Action { get; init; }
    public Guid? SourceBlockId { get; init; }
    public Guid? BlockId { get; init; }
    public Guid? EndBlockId { get; init; }
    public int Start { get; init; }
    public int End { get; init; }
    public IReadOnlyCollection<DocumentTextRun>? Runs { get; init; }
    public string? Text { get; init; }
    public string? Link { get; init; }
    public DocumentBlockType? Type { get; init; }
    public TextAlignment? Alignment { get; init; }
    public int? ListLevel { get; init; }
    public int? ListStartAt { get; init; }
    public string? Bookmark { get; init; }
    public DocumentPageSetup? PageSetup { get; init; }
    public string? Caption { get; init; }
    public string? TablePath { get; init; }
    public int ImageIndex { get; init; }
    public decimal? Value { get; init; }
    public int Row { get; init; }
    public int Column { get; init; }
    public decimal? WidthMm { get; init; }
    public string? ImageDataBase64 { get; init; }
    public string? ContentType { get; init; }
}
