// Описывает исходный абзац для предпросмотра импортированного документа.
using DiplomaGit.Domain.Documents;

namespace DiplomaGit.Application.Contracts.Documents.Models;

/// <summary>Read-only text accompanying an object in the original DOCX.</summary>
public sealed record ImportedParagraphPreview
{
    public required string Text
    {
        get; init;
    }
    public required ParagraphStyleDefinition Formatting
    {
        get; init;
    }
    public IReadOnlyCollection<DocumentTextRun> Runs { get; init; } = [];
    public bool BeforeImage
    {
        get; init;
    }
}
