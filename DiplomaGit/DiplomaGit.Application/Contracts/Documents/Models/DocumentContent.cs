namespace DiplomaGit.Application.Contracts.Documents.Models;

public sealed record DocumentContent
{
    public IReadOnlyCollection<DocumentBlock> Blocks { get; init; } = [];

}
