using System.Text.Json.Serialization;

namespace DiplomaGit.Domain.Documents;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SectionStyleOverrideDefinition
{
    public DocumentSectionKind SectionKind { get; init; }
    public PageLayoutOverrideDefinition? Page { get; init; }
    public HeaderFooterOverrideDefinition? HeaderFooter { get; init; }
    public PageNumberingOverrideDefinition? PageNumbering { get; init; }
    public bool? FirstBlockStartsOnNewPage { get; init; }
    public SemanticBlockKind? DefaultHeadingBlock { get; init; }
    public bool? RestartObjectNumbering { get; init; }
    public IReadOnlyCollection<SemanticBlockStyleOverrideDefinition> BlockStyles { get; init; } = [];
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record PageLayoutOverrideDefinition
{
    public PageSize? Size { get; init; }
    public PageOrientation? Orientation { get; init; }
    public decimal? MarginLeftMm { get; init; }
    public decimal? MarginRightMm { get; init; }
    public decimal? MarginTopMm { get; init; }
    public decimal? MarginBottomMm { get; init; }
    public decimal? GutterMm { get; init; }
    public bool? MirrorMargins { get; init; }
    public PageVerticalAlignment? VerticalAlignment { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record HeaderFooterOverrideDefinition
{
    public bool? HeaderEnabled { get; init; }
    public bool? FooterEnabled { get; init; }
    public string? HeaderText { get; init; }
    public string? FooterText { get; init; }
    public decimal? HeaderDistanceMm { get; init; }
    public decimal? FooterDistanceMm { get; init; }
    public bool? DifferentFirstPage { get; init; }
    public bool? DifferentOddAndEvenPages { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record PageNumberingOverrideDefinition
{
    public bool? Enabled { get; init; }
    public bool? ShowNumber { get; init; }
    public int? StartAt { get; init; }
    public PageNumberFormat? Format { get; init; }
    public PageNumberPosition? Position { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SemanticBlockStyleOverrideDefinition
{
    public SemanticBlockKind Kind { get; init; }
    public required ParagraphStyleOverrideDefinition Paragraph { get; init; }
}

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
