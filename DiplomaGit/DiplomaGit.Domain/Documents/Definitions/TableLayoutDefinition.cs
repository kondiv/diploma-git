using System.Text.Json.Serialization;

namespace DiplomaGit.Domain.Documents;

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

    public static TableLayoutDefinition Gost => DocumentStyleDefinition.Gost7322017().BlockStyles.Get(SemanticBlockKind.Table).Table!;
}
