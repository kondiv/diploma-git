// Описывает блок документа и исходные свойства, необходимые для сохранения оформления.
using DiplomaGit.Domain.Documents;

namespace DiplomaGit.Application.Contracts.Documents.Models;

public sealed record DocumentBlock
{
    public TextAlignment? Alignment { get; init; }
    public bool? Checked { get; init; }

    public DocumentPageSetup? PageSetup { get; init; }

    /// <summary>Stable server identifier used by text comments.</summary>
    public Guid? BlockId { get; init; }

    /// <summary>Серверный идентификатор элемента исходного импортированного DOCX.</summary>
    public string? SourceId
    {
        get; init;
    }
    public string? FormattingSourceId
    {
        get; init;
    }
    public string? DisplayNumber
    {
        get; init;
    }
    public IReadOnlyCollection<string> SourceBookmarks { get; init; } = [];
    public bool IsReadOnly
    {
        get; init;
    }
    public ParagraphStyleDefinition? Formatting
    {
        get; init;
    }
    public IReadOnlyCollection<ImportedContentsEntry>? ImportedContents
    {
        get; init;
    }
    public bool PageBreakAfter
    {
        get; init;
    }
    public bool KeepWithNextBlock
    {
        get; init;
    }
    public ImportedParagraphPreview? ImportedImageCaption
    {
        get; init;
    }

    public required DocumentBlockType Type
    {
        get; init;
    }

    public required string Text
    {
        get; init;
    }

    /// <summary>Фрагменты со ссылками и ручным выделением. Их объединённый текст обязан совпадать с Text.</summary>
    public IReadOnlyCollection<DocumentTextRun>? Runs
    {
        get; init;
    }

    /// <summary>Общий ключ продолжения списка; null начинает новый список после обычного абзаца.</summary>
    public string? ListId
    {
        get; init;
    }
    public bool? ListIncludeParentNumbers { get; init; }

    public int? ListLevel
    {
        get; init;
    }
    public int? ListStartAt
    {
        get; init;
    }
    public string? Bookmark
    {
        get; init;
    }
    public string? Caption
    {
        get; init;
    }
    /// <summary>Обозначение с номером, например «Рисунок 1.1»; null включает автоматическую нумерацию.</summary>
    public string? CaptionPrefix
    {
        get; init;
    }
    public DocumentTable? Table
    {
        get; init;
    }
    public DocumentImage? Image
    {
        get; init;
    }
}
