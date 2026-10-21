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
                List(SemanticBlockKind.UnorderedList, body, "•", ListNumberFormat.Bullet),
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
                    compact with { Alignment = TextAlignment.Center, FirstLineIndentMm = 0, KeepWithNext = true }),
                Block(SemanticBlockKind.TableCell, compact with { FirstLineIndentMm = 0 }),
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
                Separator = " - ",
                EndPunctuation = string.Empty,
                Numbering = CounterDefinition.WithinSection
            }
        };
}
