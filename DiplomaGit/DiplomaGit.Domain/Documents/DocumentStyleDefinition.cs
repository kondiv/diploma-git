using System.Text.Json.Serialization;

using System.Text.Json;

namespace DiplomaGit.Domain.Documents;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record DocumentStyleDefinition
{
    public const int CurrentSchemaVersion = 2;

    public int SchemaVersion { get; init; } = CurrentSchemaVersion;
    public required DocumentLayoutDefinition Layout { get; init; }
    public required SemanticBlockStylesDefinition BlockStyles { get; init; }
    public required DocumentRulesDefinition Rules { get; init; }
    public InlineStylesDefinition InlineStyles { get; init; } = new();
    public IReadOnlyCollection<SectionStyleOverrideDefinition> SectionOverrides { get; init; } = [];

    /// <summary>Полный снимок schemaVersion 1, сохранённый миграцией без потери пользовательских полей.</summary>
    public JsonElement? LegacyConfiguration { get; init; }

    public static DocumentStyleDefinition Gost7322017()
    {
        var body = ParagraphStyleDefinition.Body();
        var heading = ParagraphStyleDefinition.Heading(pageBreakBefore: false);
        var compact = body with
        {
            FontSizePt = 12,
            LineSpacing = LineSpacingDefinition.SingleLine
        };

        return new DocumentStyleDefinition
        {
            Layout = DocumentLayoutDefinition.Gost7322017(),
            BlockStyles = SemanticBlockStylesDefinition.Gost7322017(body, heading, compact),
            Rules = DocumentRulesDefinition.Gost7322017(),
            SectionOverrides =
            [
                new SectionStyleOverrideDefinition
                {
                    SectionKind = DocumentSectionKind.TitlePage,
                    PageNumbering = new PageNumberingOverrideDefinition { ShowNumber = false }
                },
                new SectionStyleOverrideDefinition
                {
                    SectionKind = DocumentSectionKind.TableOfContents,
                    FirstBlockStartsOnNewPage = true
                },
                new SectionStyleOverrideDefinition
                {
                    SectionKind = DocumentSectionKind.Structural,
                    FirstBlockStartsOnNewPage = true,
                    DefaultHeadingBlock = SemanticBlockKind.StructuralHeading
                },
                new SectionStyleOverrideDefinition
                {
                    SectionKind = DocumentSectionKind.Chapter,
                    FirstBlockStartsOnNewPage = true,
                    DefaultHeadingBlock = SemanticBlockKind.Heading1
                },
                new SectionStyleOverrideDefinition
                {
                    SectionKind = DocumentSectionKind.Bibliography,
                    FirstBlockStartsOnNewPage = true,
                    DefaultHeadingBlock = SemanticBlockKind.StructuralHeading
                },
                new SectionStyleOverrideDefinition
                {
                    SectionKind = DocumentSectionKind.Appendix,
                    FirstBlockStartsOnNewPage = true,
                    DefaultHeadingBlock = SemanticBlockKind.AppendixLabel,
                    RestartObjectNumbering = true
                }
            ]
        };
    }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record DocumentLayoutDefinition
{
    public required PageLayoutDefinition Page { get; init; }
    public required HeaderFooterDefinition HeaderFooter { get; init; }
    public required PageNumberingDefinition PageNumbering { get; init; }
    public PrintMode PrintMode { get; init; } = PrintMode.OneSided;
    public string DefaultLanguageTag { get; init; } = "ru-RU";
    public bool AutoHyphenation { get; init; }

    public static DocumentLayoutDefinition Gost7322017() => new()
    {
        Page = new PageLayoutDefinition
        {
            Size = PageSize.A4,
            Orientation = PageOrientation.Portrait,
            MarginLeftMm = 30,
            MarginRightMm = 15,
            MarginTopMm = 20,
            MarginBottomMm = 20,
            Columns = new PageColumnsDefinition()
        },
        HeaderFooter = new HeaderFooterDefinition
        {
            HeaderDistanceMm = 12.5m,
            FooterDistanceMm = 10,
            DifferentFirstPage = true,
            Header = HeaderFooterContentDefinition.Empty,
            Footer = HeaderFooterContentDefinition.Empty
        },
        PageNumbering = new PageNumberingDefinition
        {
            Enabled = true,
            StartAt = 1,
            Format = PageNumberFormat.Arabic,
            Position = PageNumberPosition.BottomCenter,
            ShowOnFirstPage = false
        }
    };
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record PageLayoutDefinition
{
    public PageSize Size { get; init; } = PageSize.A4;
    public PageOrientation Orientation { get; init; } = PageOrientation.Portrait;
    public decimal MarginLeftMm { get; init; }
    public decimal MarginRightMm { get; init; }
    public decimal MarginTopMm { get; init; }
    public decimal MarginBottomMm { get; init; }
    public decimal GutterMm { get; init; }
    public bool MirrorMargins { get; init; }
    public PageVerticalAlignment VerticalAlignment { get; init; } = PageVerticalAlignment.Top;
    public required PageColumnsDefinition Columns { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record PageColumnsDefinition
{
    public int Count { get; init; } = 1;
    public decimal SpacingMm { get; init; } = 12.5m;
    public bool EqualWidth { get; init; } = true;
    public bool Separator { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record HeaderFooterDefinition
{
    public decimal HeaderDistanceMm { get; init; }
    public decimal FooterDistanceMm { get; init; }
    public bool DifferentFirstPage { get; init; }
    public bool DifferentOddAndEvenPages { get; init; }
    public required HeaderFooterContentDefinition Header { get; init; }
    public required HeaderFooterContentDefinition Footer { get; init; }
    public HeaderFooterContentDefinition? FirstPageHeader { get; init; }
    public HeaderFooterContentDefinition? FirstPageFooter { get; init; }
    public HeaderFooterContentDefinition? EvenPageHeader { get; init; }
    public HeaderFooterContentDefinition? EvenPageFooter { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record HeaderFooterContentDefinition
{
    public bool Enabled { get; init; }
    public string Text { get; init; } = string.Empty;
    public TextAlignment Alignment { get; init; } = TextAlignment.Center;
    public required ParagraphStyleDefinition Paragraph { get; init; }

    public static HeaderFooterContentDefinition Empty => new()
    {
        Paragraph = ParagraphStyleDefinition.Body() with
        {
            FontSizePt = 10,
            LineSpacing = LineSpacingDefinition.SingleLine,
            FirstLineIndentMm = 0,
            Alignment = TextAlignment.Center
        }
    };
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record PageNumberingDefinition
{
    public bool Enabled { get; init; }
    public int StartAt { get; init; } = 1;
    public PageNumberFormat Format { get; init; } = PageNumberFormat.Arabic;
    public PageNumberPosition Position { get; init; } = PageNumberPosition.BottomCenter;
    public bool ShowOnFirstPage { get; init; }
    public string Prefix { get; init; } = string.Empty;
    public string Suffix { get; init; } = string.Empty;
}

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

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record LineSpacingDefinition
{
    public LineSpacingMode Mode { get; init; } = LineSpacingMode.Multiple;
    public decimal Value { get; init; } = 1.5m;
    public MeasurementUnit Unit { get; init; } = MeasurementUnit.Multiplier;

    public static LineSpacingDefinition SingleLine => new() { Value = 1 };
    public static LineSpacingDefinition OneAndHalf => new() { Value = 1.5m };
}

public enum PageSize { A4, A3 }

public enum PageOrientation { Portrait, Landscape }

public enum PageVerticalAlignment { Top, Center, Bottom, Justify }

public enum PrintMode { OneSided, TwoSided }

public enum TextAlignment { Left, Center, Right, Justify }

public enum TextTransform { None, Uppercase, Lowercase }

public enum LineSpacingMode { Multiple, Exact, AtLeast }

public enum MeasurementUnit { Multiplier, Point }

public enum PageNumberFormat { Arabic, UpperRoman, LowerRoman, UpperLetter, LowerLetter }

public enum PageNumberPosition
{
    TopLeft,
    TopCenter,
    TopRight,
    BottomLeft,
    BottomCenter,
    BottomRight
}
