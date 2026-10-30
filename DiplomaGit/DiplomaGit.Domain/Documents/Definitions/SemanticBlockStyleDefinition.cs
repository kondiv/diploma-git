using System.Text.Json.Serialization;

namespace DiplomaGit.Domain.Documents;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SemanticBlockStyleDefinition
{
    public SemanticBlockKind Kind { get; init; }
    public required ParagraphStyleDefinition Paragraph { get; init; }
    public ListLayoutDefinition? List { get; init; }
    public TocEntryLayoutDefinition? Toc { get; init; }
    public ObjectLayoutDefinition? ObjectLayout { get; init; }
    public CaptionLayoutDefinition? Caption { get; init; }
    public TableLayoutDefinition? Table { get; init; }
    public FormulaLayoutDefinition? Formula { get; init; }
    public FootnoteLayoutDefinition? Footnote { get; init; }
}
