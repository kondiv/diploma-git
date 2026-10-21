namespace DiplomaGit.Application.Contracts.Documents.Models;

public sealed record DocumentBlock
{
    public required DocumentBlockType Type { get; init; }

    public required string Text { get; init; }

    /// <summary>Фрагменты со ссылками и ручным выделением. Их объединённый текст обязан совпадать с Text.</summary>
    public IReadOnlyCollection<DocumentTextRun>? Runs { get; init; }

    /// <summary>Общий ключ продолжения списка; null начинает новый список после обычного абзаца.</summary>
    public string? ListId { get; init; }
    public int? ListLevel { get; init; }
    public int? ListStartAt { get; init; }
    public string? Bookmark { get; init; }
    public string? Caption { get; init; }
    /// <summary>Обозначение с номером, например «Рисунок 1.1»; null включает автоматическую нумерацию.</summary>
    public string? CaptionPrefix { get; init; }
    public DocumentTable? Table { get; init; }
    public DocumentImage? Image { get; init; }
}
