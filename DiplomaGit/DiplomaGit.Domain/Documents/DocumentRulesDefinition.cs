using System.Text.Json.Serialization;

namespace DiplomaGit.Domain.Documents;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record DocumentRulesDefinition
{
    public required HeadingNumberingRulesDefinition HeadingNumbering { get; init; }
    public required ObjectNumberingRulesDefinition ObjectNumbering { get; init; }
    public required CrossReferenceRulesDefinition CrossReferences { get; init; }
    public required TableOfContentsRulesDefinition TableOfContents { get; init; }
    public required BibliographyRulesDefinition Bibliography { get; init; }
    public required AppendixRulesDefinition Appendices { get; init; }
    public required FormattingControlRulesDefinition FormattingControl { get; init; }

    public static DocumentRulesDefinition Gost7322017() => DocumentStyleDefinition.Gost7322017().Rules;
}
