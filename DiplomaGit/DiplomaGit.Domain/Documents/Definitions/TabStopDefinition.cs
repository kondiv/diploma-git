using System.Text.Json.Serialization;

namespace DiplomaGit.Domain.Documents;

#pragma warning disable CA1720
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record TabStopDefinition
{
    public decimal PositionMm { get; init; }
    public TabAlignment Alignment { get; init; }
    public TabLeader Leader { get; init; }
}
