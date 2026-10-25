using System.Text.Json.Serialization;

namespace DiplomaGit.Domain.Documents;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record HeadingNumberingRulesDefinition
{
    public bool Enabled { get; init; }
    public int MaximumDepth { get; init; }
    public required string Separator { get; init; }
    public required string NumberSuffix { get; init; }
    public bool TrailingPeriod { get; init; }
}
