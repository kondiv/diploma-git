namespace DiplomaGit.Application.Contracts.Documents.Models;

/// <summary>Objects embedded after the text of a table cell.</summary>
public sealed record DocumentTableCellContent
{
    public DocumentTable? NestedTable { get; init; }

    public IReadOnlyList<DocumentImage> Images { get; init; } = [];
}
