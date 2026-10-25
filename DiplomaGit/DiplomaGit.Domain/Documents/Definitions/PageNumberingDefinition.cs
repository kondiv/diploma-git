using System.Text.Json.Serialization;

using System.Text.Json;

namespace DiplomaGit.Domain.Documents;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record PageNumberingDefinition
{
    /// <summary>Physical page on which displayed numbering starts.</summary>
    public int FirstNumberedPage { get; init; } = 1;
    public bool Enabled { get; init; }
    public int StartAt { get; init; } = 1;
    public PageNumberFormat Format { get; init; } = PageNumberFormat.Arabic;
    public PageNumberPosition Position { get; init; } = PageNumberPosition.BottomCenter;
    public bool ShowOnFirstPage { get; init; }
    public string Prefix { get; init; } = string.Empty;
    public string Suffix { get; init; } = string.Empty;
}
