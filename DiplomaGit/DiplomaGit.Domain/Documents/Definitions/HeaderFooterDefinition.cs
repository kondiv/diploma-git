using System.Text.Json.Serialization;

using System.Text.Json;

namespace DiplomaGit.Domain.Documents;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record HeaderFooterDefinition
{
    public decimal HeaderDistanceMm { get; init; }
    public decimal FooterDistanceMm { get; init; }
    public bool DifferentFirstPage { get; init; }
    public bool DifferentOddAndEvenPages { get; init; }
    public required HeaderFooterContentDefinition Header { get; init; }
    public required HeaderFooterContentDefinition Footer { get; init; }
    public HeaderFooterContentDefinition? FirstPageHeader { get; init; }
    public HeaderFooterContentDefinition? FirstPageFooter { get; init; }
    public HeaderFooterContentDefinition? EvenPageHeader { get; init; }
    public HeaderFooterContentDefinition? EvenPageFooter { get; init; }
}
