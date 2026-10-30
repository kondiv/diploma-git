using System.Text.Json.Serialization;

namespace DiplomaGit.Domain.Documents;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record PageLayoutOverrideDefinition
{
    public PageSize? Size { get; init; }
    public PageOrientation? Orientation { get; init; }
    public decimal? MarginLeftMm { get; init; }
    public decimal? MarginRightMm { get; init; }
    public decimal? MarginTopMm { get; init; }
    public decimal? MarginBottomMm { get; init; }
    public decimal? GutterMm { get; init; }
    public bool? MirrorMargins { get; init; }
    public PageVerticalAlignment? VerticalAlignment { get; init; }
}
