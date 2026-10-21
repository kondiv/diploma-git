using System.Text.Json.Serialization;

namespace DiplomaGit.Domain.Documents;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ParagraphStyleOverrideDefinition
{
    public AdvancedParagraphDefinition? Advanced { get; init; }
    public string? FontFamily { get; init; }
    public decimal? FontSizePt { get; init; }
    public string? Color { get; init; }
    public bool? Bold { get; init; }
    public bool? Italic { get; init; }
    public bool? Underline { get; init; }
    public bool? StrikeThrough { get; init; }
    public bool? SmallCaps { get; init; }
    public TextTransform? TextTransform { get; init; }
    public decimal? CharacterSpacingPt { get; init; }
    public int? CharacterScalePercent { get; init; }
    public TextAlignment? Alignment { get; init; }
    public LineSpacingDefinition? LineSpacing { get; init; }
    public decimal? FirstLineIndentMm { get; init; }
    public decimal? LeftIndentMm { get; init; }
    public decimal? RightIndentMm { get; init; }
    public decimal? SpaceBeforeMm { get; init; }
    public decimal? SpaceAfterMm { get; init; }
    public bool? PageBreakBefore { get; init; }
    public bool? KeepWithNext { get; init; }
    public bool? KeepLinesTogether { get; init; }
    public bool? WidowControl { get; init; }
    public bool? SuppressHyphenation { get; init; }
}
