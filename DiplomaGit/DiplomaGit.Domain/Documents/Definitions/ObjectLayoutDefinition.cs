using System.Text.Json.Serialization;

namespace DiplomaGit.Domain.Documents;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ObjectLayoutDefinition
{
    public TextAlignment Alignment { get; init; } = TextAlignment.Center;
    public decimal MaxWidthPercent { get; init; } = 100;
    public bool KeepWithCaption { get; init; } = true;
    public bool AllowA3Section { get; init; } = true;

    public static ObjectLayoutDefinition Centered => new();
}
