using System.Text.Json.Serialization;

namespace DiplomaGit.Domain.Documents;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record TableOfContentsRulesDefinition
{
    public bool AutoGenerate { get; init; }
    public int MinimumHeadingLevel { get; init; }
    public int MaximumHeadingLevel { get; init; }
    public bool IncludeStructuralHeadings { get; init; }
    public bool IncludePageNumbers { get; init; }
    public bool UseDotLeader { get; init; }
}
