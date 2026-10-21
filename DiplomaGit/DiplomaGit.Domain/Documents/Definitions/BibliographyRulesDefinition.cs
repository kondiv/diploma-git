using System.Text.Json.Serialization;

namespace DiplomaGit.Domain.Documents;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record BibliographyRulesDefinition
{
    public required string DescriptionStandard { get; init; }
    public required string CitationStandard { get; init; }
    public BibliographyOrdering Ordering { get; init; }
    public required string CitationTemplate { get; init; }
}
