namespace DiplomaGit.Domain.Documents;

public sealed record ResolvedSectionStyleDefinition
{
    public required DocumentLayoutDefinition Layout { get; init; }
    public bool FirstBlockStartsOnNewPage { get; init; }
    public SemanticBlockKind? DefaultHeadingBlock { get; init; }
    public bool RestartObjectNumbering { get; init; }
}
