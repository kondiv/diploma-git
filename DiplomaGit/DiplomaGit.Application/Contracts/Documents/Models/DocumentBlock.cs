namespace DiplomaGit.Application.Contracts.Documents.Models;

public sealed record DocumentBlock
{
    public required DocumentBlockType Type { get; init; }

    public required string Text { get; init; }
}
