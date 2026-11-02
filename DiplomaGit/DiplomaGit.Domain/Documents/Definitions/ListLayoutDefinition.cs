using System.Text.Json.Serialization;

namespace DiplomaGit.Domain.Documents;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ListLayoutDefinition
{
    public required string Marker { get; init; }
    public ListNumberFormat NumberFormat { get; init; }
    public int Level { get; init; } = 1;
    public decimal LeftIndentMm { get; init; }
    public decimal LevelIndentStepMm { get; init; } = 12.5m;
    public decimal HangingIndentMm { get; init; }
    public bool RestartAfterHigherLevel { get; init; } = true;
    public bool IncludeParentNumbers { get; init; }
}
