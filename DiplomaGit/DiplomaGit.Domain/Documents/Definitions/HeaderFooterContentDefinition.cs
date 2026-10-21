using System.Text.Json.Serialization;

using System.Text.Json;

namespace DiplomaGit.Domain.Documents;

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
