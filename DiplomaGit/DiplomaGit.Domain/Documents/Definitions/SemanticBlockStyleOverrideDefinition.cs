using System.Text.Json.Serialization;

namespace DiplomaGit.Domain.Documents;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SemanticBlockStyleOverrideDefinition
{
    public SemanticBlockKind Kind { get; init; }
    public required ParagraphStyleOverrideDefinition Paragraph { get; init; }
}
