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
}

public sealed record DocumentTextRun
{
    public required string Text { get; init; }
    /// <summary>null — начертание стиля; true/false — ручное переопределение, сохраняемое при смене стиля.</summary>
    public bool? Bold { get; init; }
    /// <summary>Абсолютная ссылка http, https, mailto либо внутренняя закладка #name.</summary>
    public string? Link { get; init; }
}
