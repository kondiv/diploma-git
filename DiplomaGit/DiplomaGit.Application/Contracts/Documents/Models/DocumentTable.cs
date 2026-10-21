namespace DiplomaGit.Application.Contracts.Documents.Models;

public sealed record DocumentTable
{
    public required IReadOnlyList<IReadOnlyList<string>> Rows { get; init; }
    public bool HeaderRow { get; init; } = true;
}
