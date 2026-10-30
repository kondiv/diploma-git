using System.Text.Json.Serialization;

using System.Text.Json;

namespace DiplomaGit.Domain.Documents;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ParagraphStyleDefinition
{
    public AdvancedParagraphDefinition Advanced { get; init; } = new();
    public required string FontFamily { get; init; }
    public decimal FontSizePt { get; init; }
    public required string Color { get; init; }
    public bool Bold { get; init; }
    public bool Italic { get; init; }
    public bool Underline { get; init; }
    public bool StrikeThrough { get; init; }
    public bool SmallCaps { get; init; }
    public TextTransform TextTransform { get; init; }
    public decimal CharacterSpacingPt { get; init; }
    public int CharacterScalePercent { get; init; } = 100;
    public TextAlignment Alignment { get; init; }
    public required LineSpacingDefinition LineSpacing { get; init; }
    public decimal FirstLineIndentMm { get; init; }
    public decimal LeftIndentMm { get; init; }
    public decimal RightIndentMm { get; init; }
    public decimal SpaceBeforeMm { get; init; }
    public decimal SpaceAfterMm { get; init; }
    public bool PageBreakBefore { get; init; }
    public bool KeepWithNext { get; init; }
    public bool KeepLinesTogether { get; init; }
    public bool WidowControl { get; init; } = true;
    public bool SuppressHyphenation { get; init; }

    public static ParagraphStyleDefinition Body() => new()
    {
        FontFamily = "Times New Roman",
        FontSizePt = 14,
        Color = "#000000",
        Alignment = TextAlignment.Justify,
        LineSpacing = LineSpacingDefinition.OneAndHalf,
        FirstLineIndentMm = 12.5m
    };

    public static ParagraphStyleDefinition Heading(bool pageBreakBefore) => new()
    {
        FontFamily = "Times New Roman",
        FontSizePt = 14,
        Color = "#000000",
        Bold = true,
        Alignment = TextAlignment.Left,
        LineSpacing = LineSpacingDefinition.OneAndHalf,
        FirstLineIndentMm = 12.5m,
        PageBreakBefore = pageBreakBefore,
        KeepWithNext = true,
        KeepLinesTogether = true,
        SuppressHyphenation = true
    };
}
