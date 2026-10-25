using System.Text.Json.Serialization;

namespace DiplomaGit.Domain.Documents;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CounterDefinition
{
    public NumberingScope Scope { get; init; }
    public string Separator { get; init; } = ".";
    public int StartAt { get; init; } = 1;

    public static CounterDefinition WithinSection => new() { Scope = NumberingScope.WithinSection };
}
