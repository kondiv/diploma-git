namespace DiplomaGit.Application.Contracts.Documents.Models;

public sealed record DocumentTextRun
{
    public required string Text { get; init; }
    /// <summary>null — начертание стиля; true/false — ручное переопределение, сохраняемое при смене стиля.</summary>
    public bool? Bold { get; init; }
    /// <summary>Абсолютная ссылка http, https, mailto либо внутренняя закладка #name.</summary>
    public string? Link { get; init; }
}
