using System.Text.Json.Serialization;

namespace DiplomaGit.Domain.Documents;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record AppendixRulesDefinition
{
    public bool StartOnNewPage { get; init; }
    public bool RequireTextReference { get; init; }
    public required string DesignationSequence { get; init; }
    public bool RestartObjectNumbering { get; init; }
}
