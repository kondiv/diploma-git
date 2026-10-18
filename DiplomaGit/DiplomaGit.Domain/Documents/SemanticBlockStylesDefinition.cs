using System.Text.Json.Serialization;

namespace DiplomaGit.Domain.Documents;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SemanticBlockStylesDefinition
{
    public IReadOnlyCollection<SemanticBlockStyleDefinition> Styles { get; init; } = [];

    public SemanticBlockStyleDefinition Get(SemanticBlockKind kind) =>
        Styles.Single(style => style.Kind == kind);

    internal static SemanticBlockStylesDefinition Gost7322017(
        ParagraphStyleDefinition body,
        ParagraphStyleDefinition heading,
        ParagraphStyleDefinition compact)
    {
        var structuralHeading = heading with
        {
            Alignment = TextAlignment.Center,
            FirstLineIndentMm = 0,
            PageBreakBefore = true,
            TextTransform = TextTransform.Uppercase
        };
        var heading1 = heading with { PageBreakBefore = true };
        var caption = body with
        {
            Alignment = TextAlignment.Center,
            LineSpacing = LineSpacingDefinition.SingleLine,
            FirstLineIndentMm = 0,
            KeepWithNext = true,
            SuppressHyphenation = true
        };
        var toc = body with
        {
            Alignment = TextAlignment.Left,
            FirstLineIndentMm = 0,
            LineSpacing = LineSpacingDefinition.OneAndHalf
        };

        return new SemanticBlockStylesDefinition
        {
            Styles =
            [
                Block(SemanticBlockKind.Body, body),
                Block(SemanticBlockKind.StructuralHeading, structuralHeading),
                Block(SemanticBlockKind.Heading1, heading1),
                Block(SemanticBlockKind.Heading2, heading),
                Block(SemanticBlockKind.Heading3, heading),
                Block(SemanticBlockKind.Heading4, heading),
                List(SemanticBlockKind.UnorderedList, body, ".", ListNumberFormat.Bullet),
                List(SemanticBlockKind.LetteredList, body, "%1)", ListNumberFormat.LowerRussianLetter),
                List(SemanticBlockKind.NumberedList, body, "%1.", ListNumberFormat.Arabic),
                Toc(SemanticBlockKind.TocEntry1, toc, 0),
                Toc(SemanticBlockKind.TocEntry2, toc, 5),
                Toc(SemanticBlockKind.TocEntry3, toc, 10),
                Toc(SemanticBlockKind.TocEntry4, toc, 15),
                Block(SemanticBlockKind.Figure, body, objectLayout: ObjectLayoutDefinition.Centered),
                Caption(SemanticBlockKind.FigureCaption, caption, CaptionPosition.Below, "Рисунок"),
                Block(SemanticBlockKind.Table, body, table: TableLayoutDefinition.Gost),
                Caption(SemanticBlockKind.TableCaption, caption with { Alignment = TextAlignment.Left },
                    CaptionPosition.Above, "Таблица"),
                Block(SemanticBlockKind.TableHeader,
                    compact with { Alignment = TextAlignment.Center, KeepWithNext = true }),
                Block(SemanticBlockKind.TableCell, compact),
                Block(SemanticBlockKind.Formula,
                    body with { Alignment = TextAlignment.Center, FirstLineIndentMm = 0 },
                    formula: FormulaLayoutDefinition.Gost),
                Block(SemanticBlockKind.FormulaExplanation, body),
                Block(SemanticBlockKind.Note, body),
                Block(SemanticBlockKind.Footnote, compact with { FontSizePt = 10 },
                    footnote: FootnoteLayoutDefinition.Gost),
                Block(SemanticBlockKind.BibliographyItem, body,
                    list: new ListLayoutDefinition
                    {
                        Marker = "%1.",
                        NumberFormat = ListNumberFormat.Arabic,
                        Level = 1,
                        LeftIndentMm = 12.5m,
                        HangingIndentMm = 6.25m
                    }),
                Block(SemanticBlockKind.AppendixLabel, structuralHeading),
                Block(SemanticBlockKind.AppendixTitle, structuralHeading with
                {
                    TextTransform = TextTransform.None,
                    PageBreakBefore = false
                }),
                Block(SemanticBlockKind.TitlePage, body)
            ]
        };
    }

    private static SemanticBlockStyleDefinition Block(
        SemanticBlockKind kind,
        ParagraphStyleDefinition paragraph,
        ListLayoutDefinition? list = null,
        ObjectLayoutDefinition? objectLayout = null,
        TableLayoutDefinition? table = null,
        FormulaLayoutDefinition? formula = null,
        FootnoteLayoutDefinition? footnote = null) => new()
        {
            Kind = kind,
            Paragraph = paragraph,
            List = list,
            ObjectLayout = objectLayout,
            Table = table,
            Formula = formula,
            Footnote = footnote
        };

    private static SemanticBlockStyleDefinition List(
        SemanticBlockKind kind,
        ParagraphStyleDefinition paragraph,
        string marker,
        ListNumberFormat format) => Block(kind, paragraph, list: new ListLayoutDefinition
        {
            Marker = marker,
            NumberFormat = format,
            Level = 1,
            LeftIndentMm = 12.5m,
            HangingIndentMm = 6.25m
        });

    private static SemanticBlockStyleDefinition Toc(
        SemanticBlockKind kind,
        ParagraphStyleDefinition paragraph,
        decimal leftIndentMm) => new()
        {
            Kind = kind,
            Paragraph = paragraph with { LeftIndentMm = leftIndentMm },
            Toc = new TocEntryLayoutDefinition
            {
                RightTabStopMm = 165,
                Leader = TabLeader.Dots,
                IncludePageNumber = true
            }
        };

    private static SemanticBlockStyleDefinition Caption(
        SemanticBlockKind kind,
        ParagraphStyleDefinition paragraph,
        CaptionPosition position,
        string label) => new()
        {
            Kind = kind,
            Paragraph = paragraph,
            Caption = new CaptionLayoutDefinition
            {
                Position = position,
                Label = label,
                Separator = " — ",
                EndPunctuation = string.Empty,
                Numbering = CounterDefinition.WithinSection
            }
        };
}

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

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ListLayoutDefinition
{
    public required string Marker { get; init; }
    public ListNumberFormat NumberFormat { get; init; }
    public int Level { get; init; } = 1;
    public decimal LeftIndentMm { get; init; }
    public decimal HangingIndentMm { get; init; }
    public bool RestartAfterHigherLevel { get; init; } = true;
    public bool IncludeParentNumbers { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record TocEntryLayoutDefinition
{
    public decimal RightTabStopMm { get; init; }
    public TabLeader Leader { get; init; }
    public bool IncludePageNumber { get; init; } = true;
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ObjectLayoutDefinition
{
    public TextAlignment Alignment { get; init; } = TextAlignment.Center;
    public decimal MaxWidthPercent { get; init; } = 100;
    public bool KeepWithCaption { get; init; } = true;
    public bool AllowA3Section { get; init; } = true;

    public static ObjectLayoutDefinition Centered => new();
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CaptionLayoutDefinition
{
    public CaptionPosition Position { get; init; }
    public required string Label { get; init; }
    public required string Separator { get; init; }
    public required string EndPunctuation { get; init; }
    public required CounterDefinition Numbering { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record TableLayoutDefinition
{
    public decimal BorderWidthPt { get; init; }
    public string BorderColor { get; init; } = "#000000";
    public decimal CellPaddingMm { get; init; }
    public bool RepeatHeaderRow { get; init; }
    public bool AllowRowBreakAcrossPages { get; init; }
    public TableWidthMode WidthMode { get; init; }
    public decimal WidthPercent { get; init; }

    public static TableLayoutDefinition Gost => new()
    {
        BorderWidthPt = 0.5m,
        CellPaddingMm = 1.9m,
        RepeatHeaderRow = true,
        AllowRowBreakAcrossPages = true,
        WidthMode = TableWidthMode.AutoFitWindow,
        WidthPercent = 100
    };
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record FormulaLayoutDefinition
{
    public TextAlignment FormulaAlignment { get; init; } = TextAlignment.Center;
    public TextAlignment NumberAlignment { get; init; } = TextAlignment.Right;
    public string NumberTemplate { get; init; } = "({number})";
    public required CounterDefinition Numbering { get; init; }
    public int BlankLinesBefore { get; init; } = 1;
    public int BlankLinesAfter { get; init; } = 1;

    public static FormulaLayoutDefinition Gost => new()
    {
        Numbering = CounterDefinition.WithinSection
    };
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record FootnoteLayoutDefinition
{
    public FootnoteMarkerFormat MarkerFormat { get; init; }
    public decimal SeparatorWidthMm { get; init; }
    public decimal SeparatorThicknessPt { get; init; }
    public bool RestartEachPage { get; init; }

    public static FootnoteLayoutDefinition Gost => new()
    {
        MarkerFormat = FootnoteMarkerFormat.ArabicSuperscript,
        SeparatorWidthMm = 30,
        SeparatorThicknessPt = 0.5m,
        RestartEachPage = false
    };
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record CounterDefinition
{
    public NumberingScope Scope { get; init; }
    public string Separator { get; init; } = ".";
    public int StartAt { get; init; } = 1;

    public static CounterDefinition WithinSection => new() { Scope = NumberingScope.WithinSection };
}

public enum SemanticBlockKind
{
    Body,
    StructuralHeading,
    Heading1,
    Heading2,
    Heading3,
    Heading4,
    UnorderedList,
    LetteredList,
    NumberedList,
    TocEntry1,
    TocEntry2,
    TocEntry3,
    TocEntry4,
    Figure,
    FigureCaption,
    Table,
    TableCaption,
    TableHeader,
    TableCell,
    Formula,
    FormulaExplanation,
    Note,
    Footnote,
    BibliographyItem,
    AppendixLabel,
    AppendixTitle,
    TitlePage
}

public enum ListNumberFormat { Bullet, Arabic, LowerRussianLetter, UpperRussianLetter, LowerLetter, UpperLetter, LowerRoman, UpperRoman, DecimalZero }

public enum TabLeader { None, Dots, Dashes, Line }

public enum CaptionPosition { Above, Below }

public enum TableWidthMode { AutoFitContents, AutoFitWindow, Fixed }

public enum FootnoteMarkerFormat { ArabicSuperscript, Asterisk }

public enum NumberingScope { Continuous, WithinSection, WithinAppendix }
