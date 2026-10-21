using System.Text.Json.Serialization;

namespace DiplomaGit.Domain.Documents;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CrossReferenceRulesDefinition
{
    public bool RequireFigureReferences { get; init; }
    public bool RequireTableReferences { get; init; }
    public bool RequireFormulaReferences { get; init; }
    public bool RequireAppendixReferences { get; init; }
}
