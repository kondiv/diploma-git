using System.Text.Json.Serialization;

namespace DiplomaGit.Domain.Documents;

#pragma warning disable CA1720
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
