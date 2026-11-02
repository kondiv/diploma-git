using System.Text.Json.Serialization;

namespace DiplomaGit.Domain.Documents;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SemanticBlockStylesDefinition
{
    public IReadOnlyCollection<SemanticBlockStyleDefinition> Styles { get; init; } = [];

    public SemanticBlockStyleDefinition Get(SemanticBlockKind kind) =>
        Styles.Single(style => style.Kind == kind);

}
