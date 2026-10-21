using System.Text.Json.Serialization;

using System.Text.Json;

namespace DiplomaGit.Domain.Documents;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record LineSpacingDefinition
{
    public LineSpacingMode Mode { get; init; } = LineSpacingMode.Multiple;
    public decimal Value { get; init; } = 1.5m;
    public MeasurementUnit Unit { get; init; } = MeasurementUnit.Multiplier;

    public static LineSpacingDefinition SingleLine => new() { Value = 1 };
    public static LineSpacingDefinition OneAndHalf => new() { Value = 1.5m };
}
