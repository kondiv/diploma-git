using System.Text.Json.Serialization;

namespace DiplomaGit.Domain.Documents;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SectionStyleOverrideDefinition
{
    public DocumentSectionKind SectionKind { get; init; }
    public PageLayoutOverrideDefinition? Page { get; init; }
    public HeaderFooterOverrideDefinition? HeaderFooter { get; init; }
    public PageNumberingOverrideDefinition? PageNumbering { get; init; }
    public bool? FirstBlockStartsOnNewPage { get; init; }
    public SemanticBlockKind? DefaultHeadingBlock { get; init; }
    public bool? RestartObjectNumbering { get; init; }
    public IReadOnlyCollection<SemanticBlockStyleOverrideDefinition> BlockStyles { get; init; } = [];
}
