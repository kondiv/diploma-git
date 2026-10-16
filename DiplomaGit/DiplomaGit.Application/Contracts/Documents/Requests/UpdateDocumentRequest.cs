using DiplomaGit.Application.Contracts.Documents.Models;

namespace DiplomaGit.Application.Contracts.Documents.Requests;

public sealed record UpdateDocumentRequest
{
    /// <summary>Новое название. Если поле отсутствует или равно null, текущее название сохраняется.</summary>
    public string? Title { get; init; }

    /// <summary>Новый стиль. Если поле отсутствует или равно null, текущий стиль сохраняется.</summary>
    public Guid? StyleId { get; init; }

    public required DocumentContent Content { get; init; }
}
