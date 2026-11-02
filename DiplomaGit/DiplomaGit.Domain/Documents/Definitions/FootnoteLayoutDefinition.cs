using System.Text.Json.Serialization;

namespace DiplomaGit.Domain.Documents;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record FootnoteLayoutDefinition
{
    public FootnoteMarkerFormat MarkerFormat { get; init; }
    public decimal SeparatorWidthMm { get; init; }
    public decimal SeparatorThicknessPt { get; init; }
    public bool RestartEachPage { get; init; }

    public static FootnoteLayoutDefinition Gost => DocumentStyleDefinition.Gost7322017().BlockStyles.Get(SemanticBlockKind.Footnote).Footnote!;
}
