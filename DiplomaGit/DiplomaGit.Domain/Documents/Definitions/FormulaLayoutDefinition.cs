using System.Text.Json.Serialization;

namespace DiplomaGit.Domain.Documents;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record FormulaLayoutDefinition
{
    public TextAlignment FormulaAlignment { get; init; } = TextAlignment.Center;
    public TextAlignment NumberAlignment { get; init; } = TextAlignment.Right;
    public string NumberTemplate { get; init; } = "({number})";
    public required CounterDefinition Numbering { get; init; }
    public int BlankLinesBefore { get; init; } = 1;
    public int BlankLinesAfter { get; init; } = 1;

    public static FormulaLayoutDefinition Gost => DocumentStyleDefinition.Gost7322017().BlockStyles.Get(SemanticBlockKind.Formula).Formula!;
}
