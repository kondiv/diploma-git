using System.Text.Json.Serialization;

namespace DiplomaGit.Domain.Documents;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CaptionLayoutDefinition
{
    public CaptionPosition Position { get; init; }
    public required string Label { get; init; }
    public required string Separator { get; init; }
    public required string EndPunctuation { get; init; }
    public required CounterDefinition Numbering { get; init; }
}
