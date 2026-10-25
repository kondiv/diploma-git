using System.Text.Json.Serialization;

namespace DiplomaGit.Domain.Documents;

#pragma warning disable CA1720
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
