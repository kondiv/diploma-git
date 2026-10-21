using System.Text.Json.Serialization;

namespace DiplomaGit.Domain.Documents;

#pragma warning disable CA1720
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record InlineStylesDefinition
{
    public string HyperlinkColor { get; init; } = "#0563C1";
    public bool HyperlinkUnderline { get; init; } = true;
}
