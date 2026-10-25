using System.Text.Json.Serialization;

namespace DiplomaGit.Domain.Documents;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record HeaderFooterOverrideDefinition
{
    public bool? HeaderEnabled { get; init; }
    public bool? FooterEnabled { get; init; }
    public string? HeaderText { get; init; }
    public string? FooterText { get; init; }
    public decimal? HeaderDistanceMm { get; init; }
    public decimal? FooterDistanceMm { get; init; }
    public bool? DifferentFirstPage { get; init; }
    public bool? DifferentOddAndEvenPages { get; init; }
}
