// Описывает строку оглавления, прочитанную из загруженного DOCX.
using DiplomaGit.Domain.Documents;

namespace DiplomaGit.Application.Contracts.Documents.Models;

/// <summary>Cached contents entry from the source DOCX, used only for its read-only preview.</summary>
public sealed record ImportedContentsEntry
{
    public required string Text
    {
        get; init;
    }
    public string? PageNumber
    {
        get; init;
    }
    public required ParagraphStyleDefinition Formatting
    {
        get; init;
    }
    public IReadOnlyCollection<DocumentTextRun> Runs { get; init; } = [];
    public decimal? TabPositionMm
    {
        get; init;
    }
    public bool DottedLeader
    {
        get; init;
    }
}
