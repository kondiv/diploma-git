using System.Text.Json.Serialization;

namespace DiplomaGit.Domain.Documents;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record TocEntryLayoutDefinition
{
    public decimal RightTabStopMm { get; init; }
    public TabLeader Leader { get; init; }
    public bool IncludePageNumber { get; init; } = true;
}
