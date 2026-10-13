using System.Text.Json.Serialization;

namespace DiplomaGit.Domain.Documents;

public sealed record DocumentStyleDefinition
{
    public int SchemaVersion { get; init; } = 1;

    public required PageLayoutDefinition Page { get; init; }

    public required ParagraphStyleDefinition Body { get; init; }

    public required ParagraphStyleDefinition Heading1 { get; init; }

    public required ParagraphStyleDefinition Heading2 { get; init; }

    public static DocumentStyleDefinition Gost7322017() => new()
    {
        Page = new PageLayoutDefinition
        {
            Size = PageSize.A4,
            Orientation = PageOrientation.Portrait,
            MarginLeftMm = 30,
            MarginRightMm = 15,
            MarginTopMm = 20,
            MarginBottomMm = 20
        },
        Body = ParagraphStyleDefinition.Body(),
        Heading1 = ParagraphStyleDefinition.Heading(pageBreakBefore: true),
        Heading2 = ParagraphStyleDefinition.Heading(pageBreakBefore: false)
    };
}

public sealed record PageLayoutDefinition
{
    public PageSize Size { get; init; } = PageSize.A4;
    public PageOrientation Orientation { get; init; } = PageOrientation.Portrait;
    public decimal MarginLeftMm { get; init; }
    public decimal MarginRightMm { get; init; }
    public decimal MarginTopMm { get; init; }
    public decimal MarginBottomMm { get; init; }
}

public sealed record ParagraphStyleDefinition
{
    public required string FontFamily { get; init; }
    public decimal FontSizePt { get; init; }
    public required string Color { get; init; }
    public bool Bold { get; init; }
    public bool Italic { get; init; }
    public bool Underline { get; init; }
    public TextAlignment Alignment { get; init; }
    public decimal LineSpacing { get; init; }
    public decimal FirstLineIndentMm { get; init; }
    public decimal LeftIndentMm { get; init; }
    public decimal RightIndentMm { get; init; }
    public decimal SpaceBeforeMm { get; init; }
    public decimal SpaceAfterMm { get; init; }
    public bool PageBreakBefore { get; init; }
    public bool KeepWithNext { get; init; }

    public static ParagraphStyleDefinition Body() => new()
    {
        FontFamily = "Times New Roman",
        FontSizePt = 14,
        Color = "#000000",
        Alignment = TextAlignment.Justify,
        LineSpacing = 1.5m,
        FirstLineIndentMm = 12.5m
    };

    public static ParagraphStyleDefinition Heading(bool pageBreakBefore) => new()
    {
        FontFamily = "Times New Roman",
        FontSizePt = 14,
        Color = "#000000",
        Bold = true,
        Alignment = TextAlignment.Left,
        LineSpacing = 1.5m,
        FirstLineIndentMm = 12.5m,
        PageBreakBefore = pageBreakBefore,
        KeepWithNext = true
    };
}

[JsonConverter(typeof(JsonStringEnumConverter<PageSize>))]
public enum PageSize { A4 }

[JsonConverter(typeof(JsonStringEnumConverter<PageOrientation>))]
public enum PageOrientation { Portrait, Landscape }

[JsonConverter(typeof(JsonStringEnumConverter<TextAlignment>))]
public enum TextAlignment { Left, Center, Right, Justify }
