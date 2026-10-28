// Передаёт несохранённое содержимое для расчёта страниц без изменения файла в хранилище.
using DiplomaGit.Application.Contracts.Documents.Models;

namespace DiplomaGit.Application.Contracts.Documents.Requests;

public sealed record CalculateDocumentLayoutRequest
{
    public required DocumentContent Content { get; init; }
}
