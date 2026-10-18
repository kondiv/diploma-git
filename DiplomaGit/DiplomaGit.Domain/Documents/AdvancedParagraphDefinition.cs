using System.Text.Json.Serialization;

namespace DiplomaGit.Domain.Documents;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record AdvancedParagraphDefinition
{
    public UnderlinePattern UnderlinePattern { get; init; } = UnderlinePattern.Single;
    public string UnderlineColor { get; init; } = "#000000";
    public bool DoubleStrikeThrough { get; init; }
    public ScriptPosition ScriptPosition { get; init; }
    public decimal PositionPt { get; init; }
    public decimal KerningPt { get; init; }
    public bool Hidden { get; init; }
    public bool Outline { get; init; }
    public bool Shadow { get; init; }
    public string? HighlightColor { get; init; }
    public string? ShadingColor { get; init; }
    public bool ContextualSpacing { get; init; }
    public bool RightToLeft { get; init; }
    public decimal DefaultTabStopMm { get; init; } = 12.5m;
    public IReadOnlyCollection<TabStopDefinition> Tabs { get; init; } = [];
    public ParagraphBordersDefinition Borders { get; init; } = new();
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record TabStopDefinition
{
    public decimal PositionMm { get; init; }
    public TabAlignment Alignment { get; init; }
    public TabLeader Leader { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ParagraphBordersDefinition
{
    public bool Top { get; init; }
    public bool Bottom { get; init; }
    public bool Left { get; init; }
    public bool Right { get; init; }
    public bool Between { get; init; }
    public BorderPattern Pattern { get; init; } = BorderPattern.Single;
    public decimal WidthPt { get; init; } = 0.5m;
    public string Color { get; init; } = "#000000";
    public decimal DistancePt { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record InlineStylesDefinition
{
    public string HyperlinkColor { get; init; } = "#0563C1";
    public bool HyperlinkUnderline { get; init; } = true;
}

// These names are the standard Word underline/border and decimal tab-stop terms.
#pragma warning disable CA1720
public enum UnderlinePattern { Single, Double, Dotted, Dash, Wave, Thick, Words }
public enum ScriptPosition { Baseline, Superscript, Subscript }
public enum TabAlignment { Left, Center, Right, Decimal, Bar }
public enum BorderPattern { Single, Double, Dotted, Dashed, Thick, Wave }
#pragma warning restore CA1720
