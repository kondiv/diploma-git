namespace DiplomaGit.Domain.Documents;

public sealed record DocumentSectionDefinition
{
    public required string Key { get; init; }
    public required string Title { get; init; }
    public DocumentSectionKind Kind { get; init; }
    public int? HeadingLevel { get; init; }
    public bool Required { get; init; }
    public bool Repeatable { get; init; }
    public IReadOnlyCollection<DocumentSectionDefinition> Children { get; init; } = [];
}
