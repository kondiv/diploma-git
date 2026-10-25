using System.Text.Json.Serialization;

namespace DiplomaGit.Domain.Documents;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ObjectNumberingRulesDefinition
{
    public required CounterDefinition Figures { get; init; }
    public required CounterDefinition Tables { get; init; }
    public required CounterDefinition Formulas { get; init; }
    public bool RestartInAppendix { get; init; }
}
