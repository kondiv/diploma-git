using System.Text.Json.Serialization;

using System.Text.Json;

namespace DiplomaGit.Domain.Documents;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record PageColumnsDefinition
{
    public int Count { get; init; } = 1;
    public decimal SpacingMm { get; init; } = 12.5m;
    public bool EqualWidth { get; init; } = true;
    public bool Separator { get; init; }
}
