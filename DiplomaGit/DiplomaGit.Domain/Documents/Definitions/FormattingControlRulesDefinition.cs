using System.Text.Json.Serialization;

namespace DiplomaGit.Domain.Documents;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record FormattingControlRulesDefinition
{
    public ManualFormattingPolicy ManualFormatting { get; init; }
    public bool ValidateStructure { get; init; }
    public bool ValidateNumbering { get; init; }
    public bool ValidateCrossReferences { get; init; }
    public bool ValidateForbiddenHyphenationInHeadings { get; init; }
}
