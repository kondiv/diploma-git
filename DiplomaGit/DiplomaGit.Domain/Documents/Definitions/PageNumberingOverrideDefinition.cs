using System.Text.Json.Serialization;

namespace DiplomaGit.Domain.Documents;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record PageNumberingOverrideDefinition
{
    public int? FirstNumberedPage { get; init; }
    public bool? Enabled { get; init; }
    public bool? ShowNumber { get; init; }
    public int? StartAt { get; init; }
    public PageNumberFormat? Format { get; init; }
    public PageNumberPosition? Position { get; init; }
}
