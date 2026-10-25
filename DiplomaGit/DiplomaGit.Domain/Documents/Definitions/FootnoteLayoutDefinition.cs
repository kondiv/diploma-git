using System.Text.Json.Serialization;

namespace DiplomaGit.Domain.Documents;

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
